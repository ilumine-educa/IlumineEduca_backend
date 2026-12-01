using System.Linq.Expressions;
using System.Text.Json;
using Azure.Identity;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Infrastructure;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public sealed class RecomendacaoAtividadeService(
    IlumineEducaContext context, InteligenciaArtificialService lume, AcessoIa acessoIa,
    ILogger<RecomendacaoAtividadeService> logger)
{
    private const int LimiteCandidatasParaIa = 20;
    private const string InstrucaoSelecao = """
        Selecione uma atividade educacional da Ilumine.Educa entre as candidatas recebidas.
        Considere a faixa etária, varie a prática ou sugira revisão. As tentativas indicam uso.
        As categorias de nível não têm ordem. Preserve as regras de segurança e não faça avaliações clínicas.
        Responda apenas com um objeto JSON no formato {"referencia":"<referência de uma candidata>"}.
        Copie a referência exatamente como recebida. Não inclua outros campos, comentários ou Markdown.
        """;
    private static readonly Expression<Func<Atividade, AtividadeElegivel>> ProjetarAtividade =
        a => new AtividadeElegivel(a.Id, a.FaseId, a.Fase.DisciplinaId, a.Nome, a.NivelDificuldade);

    public async Task<(bool CriancaEncontrada, RecomendacaoAtividadeRespostaDTO? Recomendacao)> RecomendarAsync(
        int criancaId, int? disciplinaId, int responsavelId, CancellationToken cancellationToken)
    {
        var crianca = context.Criancas.AsNoTracking()
            .Where(c => c.Id == criancaId && c.ResponsavelId == responsavelId);
        var nascimento = await crianca.Select(c => (DateOnly?)c.DataNascimento).SingleOrDefaultAsync(cancellationToken);
        if (nascimento is null)
        {
            return (false, null);
        }

        var consulta = ConsultarElegiveis(criancaId, disciplinaId, responsavelId);
        var elegiveis = await consulta.Select(ProjetarAtividade).ToListAsync(cancellationToken);
        if (elegiveis.Count == 0)
        {
            return (await crianca.AnyAsync(cancellationToken), null);
        }

        var agora = DateTime.UtcNow;
        var usos = await context.DadosUsos.AsNoTracking()
            .Where(u => u.CriancaId == criancaId && u.Crianca!.ResponsavelId == responsavelId &&
                (u.Atividade.CriancaId == null || u.Atividade.CriancaId == criancaId) &&
                u.FimAtividade > u.InicioAtividade && u.FimAtividade <= agora &&
                (disciplinaId == null || u.Atividade.Fase.DisciplinaId == disciplinaId))
            .GroupBy(u => new { u.AtividadeId, u.Atividade.Fase.DisciplinaId })
            .Select(g => new { g.Key.AtividadeId, g.Key.DisciplinaId, Tentativas = g.LongCount() })
            .ToListAsync(cancellationToken);
        var porAtividade = usos.ToDictionary(u => u.AtividadeId, u => u.Tentativas);
        var porDisciplina = usos.GroupBy(u => u.DisciplinaId)
            .ToDictionary(g => g.Key, g => g.Sum(u => u.Tentativas));

        IOrderedEnumerable<ContextoAtividade> Ordenar(IEnumerable<AtividadeElegivel> atividades) =>
            atividades.Select(a => new ContextoAtividade(a,
                    porAtividade.GetValueOrDefault(a.Id), porDisciplina.GetValueOrDefault(a.DisciplinaId)))
                .OrderBy(a => a.TentativasAtividade != 0)
                .ThenBy(a => a.TentativasDisciplina)
                .ThenBy(a => a.TentativasAtividade)
                .ThenBy(a => a.Atividade.DisciplinaId)
                .ThenBy(a => a.Atividade.Id);

        var diagnostico = new DiagnosticoRecomendacaoFoundry();
        var resultado = "falha";
        try
        {
            ContextoAtividade? escolhida = null;
            if (acessoIa.ProvedorHabilitado)
            {
                var candidatas = Ordenar(elegiveis).Take(LimiteCandidatasParaIa)
                    .ToDictionary(_ => Guid.NewGuid().ToString("N"));
                escolhida = await ConsultarIaAsync(candidatas, ObterFaixaEtaria(nascimento.Value, agora),
                    diagnostico, cancellationToken);
            }
            else
            {
                diagnostico.Motivo = "ProvedorDesabilitado";
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (escolhida is not null)
            {
                diagnostico.Etapa = "RevalidacaoCatalogo";
                var atual = await consulta.Where(a => a.Id == escolhida.Atividade.Id)
                    .Select(ProjetarAtividade).SingleOrDefaultAsync(cancellationToken);
                if (atual == escolhida.Atividade)
                {
                    resultado = "ia";
                    return (true, CriarResposta(escolhida, OrigemRecomendacao.Ia));
                }
                diagnostico.Motivo = atual is null ? "AtividadePerdeuElegibilidade" : "AtividadeAlterada";
            }

            // A disponibilidade pode mudar enquanto a consulta remota está em andamento.
            var alternativa = Ordenar(await consulta.Select(ProjetarAtividade).ToListAsync(cancellationToken)).FirstOrDefault();
            if (alternativa is null)
            {
                var criancaEncontrada = await crianca.AnyAsync(cancellationToken);
                resultado = "sem_sugestao";
                return (criancaEncontrada, null);
            }

            resultado = "regras";
            return (true, CriarResposta(alternativa, OrigemRecomendacao.Regras));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            diagnostico.Motivo = "CancelamentoCliente";
            resultado = "cancelada";
            throw;
        }
        finally
        {
            diagnostico.Registrar(logger, resultado);
        }
    }

    private IQueryable<Atividade> ConsultarElegiveis(int criancaId, int? disciplinaId, int responsavelId)
    {
        // O fluxo atual libera a primeira fase, na mesma ordem do catálogo da API.
        // A quantidade de fases informada pelo cliente não comprova desbloqueios individuais.
        return context.Atividades.AsNoTracking()
            .Where(a => (a.CriancaId == null || a.CriancaId == criancaId) &&
                context.Criancas.Any(c => c.Id == criancaId && c.ResponsavelId == responsavelId) &&
                (disciplinaId == null || a.Fase.DisciplinaId == disciplinaId) &&
                !context.Fases.Any(f => f.DisciplinaId == a.Fase.DisciplinaId && f.Id < a.FaseId));
    }

    private async Task<ContextoAtividade?> ConsultarIaAsync(
        Dictionary<string, ContextoAtividade> candidatas, string? faixaEtaria,
        DiagnosticoRecomendacaoFoundry diagnostico, CancellationToken cancellationToken)
    {
        // Todo texto livre do catálogo e do perfil fica fora da requisição. Os níveis
        // cadastrados são representados somente por categorias temporárias sem ordem.
        var disciplinas = candidatas.Values.Select(a => a.Atividade.DisciplinaId).Distinct()
            .Select((id, indice) => (Id: id, Referencia: $"d{indice + 1}"))
            .ToDictionary(item => item.Id, item => item.Referencia);
        var niveis = candidatas.Values.Select(a => a.Atividade.NivelDificuldade).OfType<string>().Distinct()
            .Select((nivel, indice) => (Nivel: nivel, Referencia: $"n{indice + 1}"))
            .ToDictionary(item => item.Nivel, item => item.Referencia);
        var dados = JsonSerializer.Serialize(new
        {
            faixaEtaria,
            candidatas = candidatas.Select(par => new
            {
                referencia = par.Key,
                disciplina = disciplinas[par.Value.Atividade.DisciplinaId],
                faseDisponivel = 1,
                nivelCadastrado = par.Value.Atividade.NivelDificuldade is { } nivel ? niveis[nivel] : null,
                tentativasDisciplina = par.Value.TentativasDisciplina,
                tentativasAtividade = par.Value.TentativasAtividade
            })
        });

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        prazo.CancelAfter(acessoIa.PrazoRecomendacao);
        try
        {
            var resposta = await lume.SelecionarAtividadeAsync(InstrucaoSelecao, dados, diagnostico, prazo.Token);
            diagnostico.Etapa = "InterpretacaoSelecao";
            prazo.Token.ThrowIfCancellationRequested();
            using var json = JsonDocument.Parse(resposta.Resposta, new JsonDocumentOptions { MaxDepth = 3 });
            var raiz = json.RootElement;

            if (raiz.ValueKind != JsonValueKind.Object || raiz.EnumerateObject().Count() != 1 ||
                !raiz.TryGetProperty("referencia", out var referencia) || referencia.ValueKind != JsonValueKind.String)
            {
                diagnostico.Motivo = "FormatoSelecaoInvalido";
                return null;
            }

            diagnostico.Etapa = "ValidacaoReferencia";
            if (!candidatas.TryGetValue(referencia.GetString()!, out var candidata))
            {
                diagnostico.Motivo = "ReferenciaInvalida";
                return null;
            }
            return candidata;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            diagnostico.Motivo = prazo.IsCancellationRequested ? "TempoLimite" : "CancelamentoProvedor";
        }
        catch (Exception erro) when (erro is AuthenticationFailedException or ConteudoBloqueadoException or
            HttpRequestException or IOException or InvalidOperationException or JsonException or ProvedorIaIndisponivelException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            diagnostico.Motivo ??= erro switch
            {
                ProvedorIaIndisponivelException => "OrcamentoEsgotado",
                AuthenticationFailedException => "FalhaCredencial",
                ConteudoBloqueadoException => "ConteudoBloqueado",
                JsonException when diagnostico.Etapa == "InterpretacaoSelecao" => "JsonSelecaoInvalido",
                JsonException => "JsonRespostaInvalido",
                HttpRequestException { HttpRequestError: HttpRequestError.ConfigurationLimitExceeded } => "RespostaAcimaDoLimite",
                HttpRequestException { StatusCode: not null } => "HttpRemoto",
                HttpRequestException or IOException when diagnostico.Etapa == "LeituraResposta" => "FalhaLeituraResposta",
                HttpRequestException or IOException => "FalhaTransporte",
                _ => "RespostaInvalida"
            };
        }

        return null;
    }

    private static string? ObterFaixaEtaria(DateOnly nascimento, DateTime agora)
    {
        var idade = CriancaService.CalcularIdade(nascimento, DateOnly.FromDateTime(agora));

        return idade switch
        {
            >= 4 and <= 6 => "4–6",
            >= 7 and <= 10 => "7–10",
            >= 11 and <= 14 => "11–14",
            _ => null
        };
    }

    private static RecomendacaoAtividadeRespostaDTO CriarResposta(ContextoAtividade escolha, OrigemRecomendacao origem) =>
        new(escolha.Atividade.Id, escolha.Atividade.FaseId, escolha.Atividade.DisciplinaId, escolha.Atividade.Nome,
            escolha.Atividade.NivelDificuldade, escolha.Justificativa, origem);

    private sealed record AtividadeElegivel(int Id, int FaseId, int DisciplinaId, string Nome, string? Dificuldade)
    {
        public string? NivelDificuldade => string.IsNullOrWhiteSpace(Dificuldade) ||
            string.Equals(Dificuldade.Trim(), "N/D", StringComparison.OrdinalIgnoreCase) ? null : Dificuldade.Trim();
    }

    private sealed record ContextoAtividade(AtividadeElegivel Atividade, long TentativasAtividade, long TentativasDisciplina)
    {
        public string Justificativa => TentativasDisciplina == 0
            ? "Experimente uma atividade para começar a praticar esta disciplina."
            : TentativasAtividade == 0
                ? "Experimente outra atividade para variar a prática nesta disciplina."
                : "Retome uma atividade já praticada para revisar o conteúdo.";
    }
}

using System.Linq.Expressions;
using System.Text.Json;
using Azure.Identity;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public sealed class RecomendacaoAtividadeService(
    IlumineEducaContext context, InteligenciaArtificialService lume, ILogger<RecomendacaoAtividadeService> logger)
{
    private const int LimiteCandidatasParaIa = 20;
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

        var candidatas = Ordenar(elegiveis).Take(LimiteCandidatasParaIa)
            .ToDictionary(_ => Guid.NewGuid().ToString("N"));
        var escolhida = await ConsultarIaAsync(candidatas, ObterFaixaEtaria(nascimento.Value, agora), cancellationToken);
        if (escolhida is not null)
        {
            var atual = await consulta.Where(a => a.Id == escolhida.Atividade.Id)
                .Select(ProjetarAtividade).SingleOrDefaultAsync(cancellationToken);
            if (atual == escolhida.Atividade)
            {
                return (true, CriarResposta(escolhida, OrigemRecomendacao.Ia));
            }
        }

        // A disponibilidade pode mudar enquanto a consulta remota está em andamento.
        var alternativa = Ordenar(await consulta.Select(ProjetarAtividade).ToListAsync(cancellationToken)).FirstOrDefault();
        return alternativa is null
            ? (await crianca.AnyAsync(cancellationToken), null)
            : (true, CriarResposta(alternativa, OrigemRecomendacao.Regras));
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
        Dictionary<string, ContextoAtividade> candidatas, string? faixaEtaria, CancellationToken cancellationToken)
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
                tentativasAtividade = par.Value.TentativasAtividade,
                justificativa = par.Value.Justificativa
            })
        });
        var mensagem = """
            Selecione uma atividade educacional entre as candidatas abaixo. Todas estão em fases disponíveis.
            Considere a faixa etária, varie a prática ou sugira revisão. Tentativas descrevem uso, sem indicar desempenho,
            aprendizagem ou dificuldade da criança. Os níveis são categorias sem ordem. Não faça avaliações clínicas.
            Responda com um único objeto JSON com exatamente os campos "referencia" e "justificativa".
            Copie ambos os campos da candidata escolhida sem alterar seus valores. Não inclua texto extra.
            """ + "\n" + dados;

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        prazo.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var resposta = await lume.PerguntarAsync(new IaPerguntaDTO { Mensagem = mensagem }, prazo.Token);
            using var json = JsonDocument.Parse(resposta.Resposta, new JsonDocumentOptions { MaxDepth = 3 });
            var raiz = json.RootElement;

            if (raiz.ValueKind == JsonValueKind.Object && raiz.EnumerateObject().Count() == 2 &&
                raiz.TryGetProperty("referencia", out var referencia) && referencia.ValueKind == JsonValueKind.String &&
                raiz.TryGetProperty("justificativa", out var justificativa) && justificativa.ValueKind == JsonValueKind.String &&
                candidatas.TryGetValue(referencia.GetString()!, out var candidata) &&
                justificativa.GetString() == candidata.Justificativa)
            {
                return candidata;
            }

            logger.LogWarning("O Lume retornou uma recomendação fora do contrato.");
        }
        catch (Exception erro) when (erro is AuthenticationFailedException or ConteudoBloqueadoException
            or HttpRequestException or IOException or InvalidOperationException or JsonException ||
            (erro is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("Falha na recomendação do Lume. Tipo técnico: {TipoFalha}.", erro.GetType().Name);
        }

        return null;
    }

    private static string? ObterFaixaEtaria(DateOnly nascimento, DateTime agora)
    {
        var hoje = DateOnly.FromDateTime(agora);
        var idade = hoje.Year - nascimento.Year;
        if (nascimento.AddYears(idade) > hoje)
        {
            idade--;
        }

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

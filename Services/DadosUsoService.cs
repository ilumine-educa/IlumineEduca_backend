using System.Data.SqlTypes;
using System.Linq.Expressions;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public enum ResultadoRegistroUso
{
    Criado, Repetido, NaoEncontrado, Invalido, Conflito
}

public sealed class DadosUsoService(IlumineEducaContext context)
{
    private static readonly Expression<Func<DadosUso, DadosUsoRespostaDTO>> ParaDTO =
        uso => new DadosUsoRespostaDTO(
            uso.Id, uso.CriancaId!.Value, uso.AtividadeId, uso.Atividade.Nome, uso.Atividade.FaseId,
            uso.Atividade.Fase.DisciplinaId, uso.NivelJogado, uso.QuantidadeFasesDesbloqueadas,
            DateTime.SpecifyKind(uso.InicioAtividade, DateTimeKind.Utc),
            DateTime.SpecifyKind(uso.FimAtividade, DateTimeKind.Utc), uso.Pausas, uso.TempoUso);

    public async Task<(ResultadoRegistroUso Resultado, DadosUsoRespostaDTO? Registro, string? Erro)> RegistrarAsync(
        int criancaId, int responsavelId, RegistrarDadosUsoDTO dto, CancellationToken cancellationToken)
    {
        var agora = DateTime.UtcNow;
        var inicioUtc = dto.InicioAtividade!.Value.UtcDateTime;
        var fimUtc = dto.FimAtividade!.Value.UtcDateTime;
        if (inicioUtc < SqlDateTime.MinValue.Value || fimUtc > agora || fimUtc <= inicioUtc)
        {
            return (ResultadoRegistroUso.Invalido, null,
                "Informe um intervalo concluído, com início anterior ao fim e datas aceitas pelo banco.");
        }

        // O SQL Server arredonda valores de colunas datetime.
        var inicio = new SqlDateTime(inicioUtc).Value;
        var fim = new SqlDateTime(fimUtc).Value;
        var duracao = fim - inicio;
        if (duracao <= TimeSpan.Zero || duracao >= TimeSpan.FromDays(1) ||
            dto.Pausas.ToTimeSpan() > duracao)
        {
            return (ResultadoRegistroUso.Invalido, null, "A duração deve ser menor que 24 horas e cobrir as pausas.");
        }

        var nivel = dto.NivelJogado.Trim();
        var fasesDesbloqueadas = dto.QuantidadeFasesDesbloqueadas!.Value;
        await using var transacao = await context.Database.BeginTransactionAsync(cancellationToken);

        // Serializa reenvios da mesma criança sem alterar o esquema.
        var proprietario = await context.Database.SqlQuery<int>($"""
            SELECT [id] AS [Value] FROM [dbo].[Crianca] WITH (UPDLOCK, HOLDLOCK)
            WHERE [id] = {criancaId} AND [responsavelId] = {responsavelId}
            """).AnyAsync(cancellationToken);
        if (!proprietario)
        {
            return (ResultadoRegistroUso.NaoEncontrado, null, null);
        }

        var atividade = await context.Atividades.AsNoTracking()
            .Where(a => a.Id == dto.AtividadeId && (a.CriancaId == null || a.CriancaId == criancaId))
            .Select(a => new { a.Id, a.Nome, a.FaseId, a.Fase.DisciplinaId })
            .SingleOrDefaultAsync(cancellationToken);
        if (atividade == null)
        {
            return (ResultadoRegistroUso.NaoEncontrado, null, null);
        }

        var anterior = await context.DadosUsos.AsNoTracking()
            .Where(uso => uso.CriancaId == criancaId && uso.AtividadeId == atividade.Id &&
                uso.InicioAtividade == inicio && uso.FimAtividade == fim)
            .OrderBy(uso => uso.Id)
            .Select(ParaDTO).FirstOrDefaultAsync(cancellationToken);
        if (anterior != null)
        {
            var repetido = anterior.NivelJogado == nivel &&
                anterior.QuantidadeFasesDesbloqueadas == fasesDesbloqueadas && anterior.Pausas == dto.Pausas;
            return repetido
                ? (ResultadoRegistroUso.Repetido, anterior, null)
                : (ResultadoRegistroUso.Conflito, null, "Já existe um registro para esta atividade e este intervalo.");
        }

        var registro = new DadosUso
        {
            CriancaId = criancaId,
            AtividadeId = atividade.Id,
            NivelJogado = nivel,
            QuantidadeFasesDesbloqueadas = fasesDesbloqueadas,
            InicioAtividade = inicio,
            FimAtividade = fim,
            Pausas = dto.Pausas,
            TempoUso = TimeOnly.FromTimeSpan(duracao - dto.Pausas.ToTimeSpan())
        };

        context.DadosUsos.Add(registro);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transacao.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 })
        {
            return (ResultadoRegistroUso.NaoEncontrado, null, null);
        }

        return (ResultadoRegistroUso.Criado, new DadosUsoRespostaDTO(
            registro.Id, criancaId, atividade.Id, atividade.Nome, atividade.FaseId, atividade.DisciplinaId,
            nivel, fasesDesbloqueadas, DateTime.SpecifyKind(inicio, DateTimeKind.Utc),
            DateTime.SpecifyKind(fim, DateTimeKind.Utc), registro.Pausas, registro.TempoUso), null);
    }

    public async Task<HistoricoDadosUsoDTO?> ConsultarHistoricoAsync(
        int criancaId, int responsavelId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (!await PertenceAoResponsavelAsync(criancaId, responsavelId, cancellationToken))
        {
            return null;
        }

        var itens = await UsosPermitidos(criancaId, responsavelId)
            .OrderByDescending(u => u.FimAtividade).ThenByDescending(u => u.Id)
            .Skip((pagina - 1) * tamanhoPagina).Take(tamanhoPagina + 1)
            .Select(ParaDTO).ToListAsync(cancellationToken);

        return new HistoricoDadosUsoDTO(itens.Take(tamanhoPagina).ToArray(), pagina, tamanhoPagina,
            itens.Count > tamanhoPagina);
    }

    public async Task<ProgressoCriancaDTO?> ConsultarProgressoAsync(
        int criancaId, int responsavelId, CancellationToken cancellationToken)
    {
        if (!await PertenceAoResponsavelAsync(criancaId, responsavelId, cancellationToken))
        {
            return null;
        }

        var agora = DateTime.UtcNow;
        var grupos = await UsosPermitidos(criancaId, responsavelId)
            .Where(u => u.FimAtividade > u.InicioAtividade && u.FimAtividade <= agora)
            .GroupBy(u => new
            {
                u.AtividadeId,
                Atividade = u.Atividade.Nome,
                u.Atividade.FaseId,
                Fase = u.Atividade.Fase.Nome,
                u.Atividade.Fase.DisciplinaId,
                Disciplina = u.Atividade.Fase.Disciplina.Nome,
                u.NivelJogado
            })
            .Select(g => new UsoAgregado(
                g.Key.AtividadeId, g.Key.Atividade, g.Key.FaseId, g.Key.Fase, g.Key.DisciplinaId,
                g.Key.Disciplina, g.Key.NivelJogado, g.LongCount(),
                g.Sum(u => (long)u.TempoUso.Hour * 3600 + u.TempoUso.Minute * 60 + u.TempoUso.Second)))
            .ToListAsync(cancellationToken);

        var atividades = grupos.GroupBy(u => new { u.AtividadeId, u.Atividade, u.FaseId, u.DisciplinaId })
            .OrderBy(g => g.Key.AtividadeId)
            .Select(g => new AtividadeConcluidaDTO(g.Key.AtividadeId, g.Key.Atividade, g.Key.FaseId, g.Key.DisciplinaId))
            .ToArray();
        var disciplinas = grupos.GroupBy(u => new { u.DisciplinaId, u.Disciplina })
            .OrderBy(g => g.Key.DisciplinaId)
            .Select(g => new ProgressoDisciplinaDTO(g.Key.DisciplinaId, g.Key.Disciplina, Resumir(g))).ToArray();
        var fases = grupos.GroupBy(u => new { u.FaseId, u.Fase, u.DisciplinaId })
            .OrderBy(g => g.Key.FaseId)
            .Select(g => new ProgressoFaseDTO(g.Key.FaseId, g.Key.Fase, g.Key.DisciplinaId, Resumir(g))).ToArray();
        var niveis = grupos.GroupBy(u => u.NivelJogado)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new UsoPorNivelDTO(g.Key, g.Sum(u => u.Tentativas))).ToArray();

        return new ProgressoCriancaDTO(criancaId, Resumir(grupos), atividades, disciplinas, fases, niveis);
    }

    private Task<bool> PertenceAoResponsavelAsync(int criancaId, int responsavelId, CancellationToken cancellationToken)
    {
        return context.Criancas.AnyAsync(c => c.Id == criancaId && c.ResponsavelId == responsavelId, cancellationToken);
    }

    private IQueryable<DadosUso> UsosPermitidos(int criancaId, int responsavelId)
    {
        return context.DadosUsos.AsNoTracking()
            .Where(uso => uso.CriancaId == criancaId && uso.Crianca!.ResponsavelId == responsavelId &&
                (uso.Atividade.CriancaId == null || uso.Atividade.CriancaId == criancaId));
    }

    private static ResumoUsoDTO Resumir(IEnumerable<UsoAgregado> usos)
    {
        return new ResumoUsoDTO(usos.Sum(u => u.Tentativas), usos.Select(u => u.AtividadeId).Distinct().Count(),
            usos.Sum(u => u.TempoUsoSegundos));
    }

    private sealed record UsoAgregado(
        int AtividadeId, string Atividade, int FaseId, string Fase, int DisciplinaId,
        string Disciplina, string NivelJogado, long Tentativas, long TempoUsoSegundos);
}

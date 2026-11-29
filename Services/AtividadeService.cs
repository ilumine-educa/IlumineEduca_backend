using System.Linq.Expressions;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public sealed class AtividadeService(IlumineEducaContext context)
{
    private static readonly Expression<Func<Atividade, AtividadeRespostaDTO>> ParaDTO =
        atividade => new AtividadeRespostaDTO(
            atividade.Id, atividade.FaseId, atividade.Fase.DisciplinaId, atividade.CriancaId,
            atividade.Nome, atividade.Habilidade, atividade.Descricao,
            atividade.DuracaoMinutos, atividade.NivelDificuldade);

    public async Task<List<AtividadeRespostaDTO>?> ListarAsync(
        int responsavelId, int? criancaId, int? faseId, CancellationToken cancellationToken)
    {
        if (criancaId.HasValue && !await context.Criancas.AnyAsync(
            crianca => crianca.Id == criancaId && crianca.ResponsavelId == responsavelId, cancellationToken))
        {
            return null;
        }

        if (faseId.HasValue && !await context.Fases.AnyAsync(fase => fase.Id == faseId, cancellationToken))
        {
            return null;
        }

        var atividades = context.Atividades.AsNoTracking()
            .Where(atividade => atividade.CriancaId == null ||
                (atividade.CriancaId == criancaId && atividade.Crianca!.ResponsavelId == responsavelId));

        if (faseId.HasValue)
        {
            atividades = atividades.Where(atividade => atividade.FaseId == faseId);
        }

        return await atividades.OrderBy(atividade => atividade.Id)
            .Select(ParaDTO).ToListAsync(cancellationToken);
    }

    public Task<AtividadeRespostaDTO?> ConsultarAsync(
        int id, int responsavelId, CancellationToken cancellationToken)
    {
        return context.Atividades.AsNoTracking()
            .Where(atividade => atividade.Id == id && (atividade.CriancaId == null ||
                atividade.Crianca!.ResponsavelId == responsavelId))
            .Select(ParaDTO).SingleOrDefaultAsync(cancellationToken);
    }
}

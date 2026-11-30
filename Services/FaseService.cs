using System.Linq.Expressions;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public class FaseService
{
    private static readonly Expression<Func<Fase, FaseRespostaDTO>> ProjetarResposta =
        fase => new FaseRespostaDTO
        {
            Id = fase.Id,
            DisciplinaId = fase.DisciplinaId,
            Nome = fase.Nome
        };

    private readonly IlumineEducaContext _context;

    public FaseService(IlumineEducaContext context)
    {
        _context = context;
    }

    public async Task<List<FaseRespostaDTO>?> ListarPorDisciplinaAsync(
        int disciplinaId, CancellationToken cancellationToken)
    {
        return await _context.Disciplinas
            .AsNoTracking()
            .Where(d => d.Id == disciplinaId)
            .Select(d => d.Fases
                .AsQueryable()
                .OrderBy(f => f.Id)
                .Select(ProjetarResposta)
                .ToList())
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<FaseRespostaDTO?> ConsultarAsync(
        int id, CancellationToken cancellationToken)
    {
        return await _context.Fases
            .AsNoTracking()
            .Where(f => f.Id == id)
            .Select(ProjetarResposta)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

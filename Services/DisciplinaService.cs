using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public class DisciplinaService
{
    private readonly IlumineEducaContext _context;

    public DisciplinaService(IlumineEducaContext context)
    {
        _context = context;
    }

    public async Task<List<DisciplinaRespostaDTO>> ListarAsync(
        CancellationToken cancellationToken)
    {
        return await ConsultarDisciplinas()
            .OrderBy(d => d.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<DisciplinaRespostaDTO?> ConsultarAsync(
        int id, CancellationToken cancellationToken)
    {
        return await ConsultarDisciplinas()
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    private IQueryable<DisciplinaRespostaDTO> ConsultarDisciplinas()
    {
        return _context.Disciplinas
            .AsNoTracking()
            .Select(d => new DisciplinaRespostaDTO
            {
                Id = d.Id,
                Nome = d.Nome,
                Descricao = d.Descricao,
                QuantidadeFases = d.QuantidadeFases
            });
    }
}

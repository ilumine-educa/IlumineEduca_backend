using Microsoft.EntityFrameworkCore;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;

namespace IlumineEduca_backend.Services;

public class AcessibilidadeService
{
    private readonly IlumineEducaContext _context;

    public AcessibilidadeService(IlumineEducaContext context)
    {
        _context = context;
    }

    public async Task<AcessibilidadeRespostaDTO?> ConsultarAsync(
        int criancaId, int responsavelId)
    {
        bool possuiAcesso = await _context.Set<Crianca>()
            .AnyAsync(c =>
                c.Id == criancaId &&
                c.ResponsavelId == responsavelId);

        if (!possuiAcesso)
        {
            return null;
        }

        var acessibilidade = await _context.Set<Acessibilidade>()
            .AsNoTracking()
            .Where(a => a.CriancaId == criancaId)
            .OrderByDescending(a => a.DataMudanca)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync();

        if (acessibilidade == null)
        {
            return null;
        }

        return ConverterDTO(acessibilidade);
    }

    public async Task<AcessibilidadeRespostaDTO?> SalvarAsync(
        int criancaId,
        int responsavelId,
        AcessibilidadeDTO dto)
    {
        bool possuiAcesso = await _context.Set<Crianca>()
            .AnyAsync(c =>
                c.Id == criancaId &&
                c.ResponsavelId == responsavelId);

        if (!possuiAcesso)
        {
            return null;
        }

        var acessibilidade = await _context.Set<Acessibilidade>()
            .Where(a => a.CriancaId == criancaId)
            .OrderByDescending(a => a.DataMudanca)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync();

        if (acessibilidade == null)
        {
            acessibilidade = new Acessibilidade
            {
                CriancaId = criancaId
            };

            _context.Set<Acessibilidade>().Add(acessibilidade);
        }

        acessibilidade.FonteAmpliada = dto.FonteAmpliada!.Value;
        acessibilidade.DarkMode = dto.DarkMode!.Value;
        acessibilidade.CoresQuentes = dto.CoresQuentes!.Value;
        acessibilidade.Audio = dto.Audio!.Value;

        acessibilidade.DataMudanca =
            DateOnly.FromDateTime(DateTime.UtcNow);

        await _context.SaveChangesAsync();

        return ConverterDTO(acessibilidade);
    }

    private static AcessibilidadeRespostaDTO ConverterDTO(
        Acessibilidade acessibilidade)
    {
        return new AcessibilidadeRespostaDTO
        {
            Id = acessibilidade.Id,
            FonteAmpliada = acessibilidade.FonteAmpliada,
            DarkMode = acessibilidade.DarkMode,
            CoresQuentes = acessibilidade.CoresQuentes,
            Audio = acessibilidade.Audio,
            DataMudanca = acessibilidade.DataMudanca,
            CriancaId = acessibilidade.CriancaId
        };
    }
}

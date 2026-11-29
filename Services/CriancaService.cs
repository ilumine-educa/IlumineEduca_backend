using Microsoft.EntityFrameworkCore;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;

namespace IlumineEduca_backend.Services;

public class CriancaService
{
    private readonly IlumineEducaContext _context;

    public CriancaService(IlumineEducaContext context)
    {
        _context = context;
    }

    public async Task<CriancaRespostaDTO?> CadastrarAsync(
        CadastroCriancaDTO dto, int responsavelId)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        if (dto.DataNascimento is not DateOnly nascimento)
        {
            return null;
        }

        if (nascimento > hoje)
        {
            return null;
        }

        int idade = CalcularIdade(nascimento, hoje);

        if (idade < 4 || idade > 14)
        {
            return null;
        }

        var crianca = new Crianca
        {
            NomeCompleto = dto.NomeCompleto.Trim(),
            DataNascimento = nascimento,
            Gosto = dto.Gosto?.Trim(),
            DataCriacaoPerfil = hoje,
            TempoIntervalo = dto.TempoIntervalo,
            Idade = idade,
            ResponsavelId = responsavelId
        };

        _context.Set<Crianca>().Add(crianca);

        await _context.SaveChangesAsync();

        return new CriancaRespostaDTO
        {
            Id = crianca.Id,
            NomeCompleto = crianca.NomeCompleto,
            DataNascimento = crianca.DataNascimento,
            Gosto = crianca.Gosto,
            Idade = crianca.Idade,
            TempoIntervalo = crianca.TempoIntervalo,
            DataCriacaoPerfil = crianca.DataCriacaoPerfil
        };
    }

    public async Task<List<CriancaRespostaDTO>> ListarAsync(
        int responsavelId)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var criancas = await _context.Set<Crianca>()
            .AsNoTracking()
            .Where(c => c.ResponsavelId == responsavelId)
            .Select(c => new CriancaRespostaDTO
            {
                Id = c.Id,
                NomeCompleto = c.NomeCompleto,
                DataNascimento = c.DataNascimento,
                Gosto = c.Gosto,
                TempoIntervalo = c.TempoIntervalo,
                DataCriacaoPerfil = c.DataCriacaoPerfil
            })
            .ToListAsync();

        foreach (var crianca in criancas)
        {
            crianca.Idade = CalcularIdade(
                crianca.DataNascimento, hoje
            );
        }

        return criancas;
    }


    public async Task<CriancaRespostaDTO?> ConsultarAsync(
        int criancaId, int responsavelId)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);

        var crianca = await _context.Set<Crianca>()
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.Id == criancaId &&
                c.ResponsavelId == responsavelId);

        if (crianca == null)
        {
            return null;
        }

        return new CriancaRespostaDTO
        {
            Id = crianca.Id,
            NomeCompleto = crianca.NomeCompleto,
            DataNascimento = crianca.DataNascimento,
            Gosto = crianca.Gosto,
            Idade = CalcularIdade(crianca.DataNascimento, hoje),
            TempoIntervalo = crianca.TempoIntervalo,
            DataCriacaoPerfil = crianca.DataCriacaoPerfil
        };
    }


    private static int CalcularIdade(
        DateOnly nascimento, DateOnly hoje)
    {
        int idade = hoje.Year - nascimento.Year;

        if (nascimento.AddYears(idade) > hoje)
        {
            idade--;
        }

        return idade;
    }
}

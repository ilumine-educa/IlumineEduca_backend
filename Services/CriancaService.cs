using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;

namespace IlumineEduca_backend.Services;

public enum ResultadoExclusaoCrianca
{
    Excluida, PossuiDependencias, NaoEncontrada
}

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

        var idade = ObterIdadeValida(dto.DataNascimento, hoje);
        if (idade == null)
        {
            return null;
        }

        var crianca = new Crianca
        {
            NomeCompleto = dto.NomeCompleto.Trim(),
            DataNascimento = dto.DataNascimento!.Value,
            Gosto = dto.Gosto?.Trim(),
            DataCriacaoPerfil = hoje,
            TempoIntervalo = dto.TempoIntervalo,
            Idade = idade.Value,
            ResponsavelId = responsavelId
        };

        _context.Set<Crianca>().Add(crianca);

        await _context.SaveChangesAsync();

        return ConverterDTO(crianca, idade.Value);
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

        return ConverterDTO(crianca, CalcularIdade(crianca.DataNascimento, hoje));
    }


    public async Task<(CriancaRespostaDTO? Crianca, bool IdadeInvalida)> AtualizarAsync(
        int criancaId, int responsavelId, CadastroCriancaDTO dto, CancellationToken cancellationToken)
    {
        var crianca = await _context.Criancas.SingleOrDefaultAsync(c =>
            c.Id == criancaId && c.ResponsavelId == responsavelId, cancellationToken);
        if (crianca == null)
        {
            return (null, false);
        }

        var idade = ObterIdadeValida(dto.DataNascimento, DateOnly.FromDateTime(DateTime.UtcNow));
        if (idade == null)
        {
            return (null, true);
        }

        crianca.NomeCompleto = dto.NomeCompleto.Trim();
        crianca.DataNascimento = dto.DataNascimento!.Value;
        crianca.Gosto = dto.Gosto?.Trim();
        crianca.TempoIntervalo = dto.TempoIntervalo;
        crianca.Idade = idade.Value;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (null, false);
        }

        return (ConverterDTO(crianca, idade.Value), false);
    }

    public async Task<ResultadoExclusaoCrianca> ExcluirAsync(
        int criancaId, int responsavelId, CancellationToken cancellationToken)
    {
        var perfil = _context.Criancas.Where(c => c.Id == criancaId && c.ResponsavelId == responsavelId);
        try
        {
            var removidos = await perfil.Where(c =>
                !c.Acessibilidades.Any() && !c.Atividades.Any() && !c.DadosUsos.Any())
                .ExecuteDeleteAsync(cancellationToken);
            if (removidos > 0)
            {
                return ResultadoExclusaoCrianca.Excluida;
            }
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            // Um registro dependente pode ter sido criado durante a exclusão.
            return ResultadoExclusaoCrianca.PossuiDependencias;
        }

        return await perfil.AnyAsync(cancellationToken)
            ? ResultadoExclusaoCrianca.PossuiDependencias
            : ResultadoExclusaoCrianca.NaoEncontrada;
    }

    private static CriancaRespostaDTO ConverterDTO(Crianca crianca, int idade)
    {
        return new CriancaRespostaDTO
        {
            Id = crianca.Id,
            NomeCompleto = crianca.NomeCompleto,
            DataNascimento = crianca.DataNascimento,
            Gosto = crianca.Gosto,
            Idade = idade,
            TempoIntervalo = crianca.TempoIntervalo,
            DataCriacaoPerfil = crianca.DataCriacaoPerfil
        };
    }

    private static int? ObterIdadeValida(DateOnly? dataNascimento, DateOnly hoje)
    {
        if (dataNascimento is not DateOnly nascimento || nascimento > hoje)
        {
            return null;
        }

        var idade = CalcularIdade(nascimento, hoje);
        return idade is >= 4 and <= 14 ? idade : null;
    }

    internal static int CalcularIdade(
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

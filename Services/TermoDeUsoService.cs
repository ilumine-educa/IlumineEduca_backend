using System.Globalization;
using System.Linq.Expressions;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

public enum ResultadoAceiteTermo
{
    Criado, Repetido, NaoEncontrado, VigenciaIndisponivel, VersaoDiferente
}

public sealed class TermoDeUsoService(IlumineEducaContext context, IConfiguration configuration)
{
    private static readonly Expression<Func<TermoDeUso, AceiteTermoDTO>> ParaDTO =
        termo => new AceiteTermoDTO(termo.Id, termo.VersaoConsentimento,
            termo.AceitacaoResponsavel, termo.DataConsentimento, termo.ValidadeConsentimento);

    public static bool VersaoValida(decimal versao)
    {
        return versao is > 0m and <= 999.99m && decimal.Round(versao, 2) == versao;
    }

    public async Task<TermosDeUsoRespostaDTO?> ConsultarAsync(int responsavelId, CancellationToken cancellationToken)
    {
        if (!await context.Responsavels.AnyAsync(r => r.Id == responsavelId, cancellationToken))
        {
            return null;
        }

        var aceites = await context.TermoDeUsos.AsNoTracking().Where(t => t.ResponsavelId == responsavelId)
            .OrderByDescending(t => t.DataConsentimento).ThenByDescending(t => t.Id)
            .Select(ParaDTO).ToListAsync(cancellationToken);

        return new TermosDeUsoRespostaDTO(ObterVigencia(DateOnly.FromDateTime(DateTime.UtcNow)), aceites);
    }

    public async Task<(ResultadoAceiteTermo Resultado, AceiteTermoDTO? Aceite)> RegistrarAsync(
        int responsavelId, decimal versao, CancellationToken cancellationToken)
    {
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var vigente = ObterVigencia(hoje);
        if (vigente == null)
        {
            return (ResultadoAceiteTermo.VigenciaIndisponivel, null);
        }
        if (versao != vigente.VersaoConsentimento)
        {
            return (ResultadoAceiteTermo.VersaoDiferente, null);
        }

        await using var transacao = await context.Database.BeginTransactionAsync(cancellationToken);
        // A entidade de aceite não possui um índice único por responsável e versão.
        var responsavelExiste = await context.Database.SqlQuery<int>($"""
            SELECT [id] AS [Value] FROM [dbo].[Responsavel] WITH (UPDLOCK, HOLDLOCK)
            WHERE [id] = {responsavelId}
            """).AnyAsync(cancellationToken);
        if (!responsavelExiste)
        {
            return (ResultadoAceiteTermo.NaoEncontrado, null);
        }

        var existente = await context.TermoDeUsos.AsNoTracking()
            .Where(t => t.ResponsavelId == responsavelId && t.VersaoConsentimento == versao &&
                t.AceitacaoResponsavel && t.ValidadeConsentimento >= hoje)
            .OrderByDescending(t => t.DataConsentimento).ThenByDescending(t => t.Id)
            .Select(ParaDTO).FirstOrDefaultAsync(cancellationToken);
        if (existente != null)
        {
            return (ResultadoAceiteTermo.Repetido, existente);
        }

        var termo = new TermoDeUso
        {
            ResponsavelId = responsavelId,
            AceitacaoResponsavel = true,
            DataConsentimento = hoje,
            ValidadeConsentimento = vigente.ValidadeConsentimento,
            VersaoConsentimento = versao
        };
        context.TermoDeUsos.Add(termo);
        await context.SaveChangesAsync(cancellationToken);
        await transacao.CommitAsync(cancellationToken);

        return (ResultadoAceiteTermo.Criado, new AceiteTermoDTO(
            termo.Id, versao, true, termo.DataConsentimento, termo.ValidadeConsentimento));
    }

    private TermoVigenteDTO? ObterVigencia(DateOnly hoje)
    {
        if (!decimal.TryParse(configuration["TermosDeUso:Versao"], NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var versao) || !VersaoValida(versao))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(configuration["TermosDeUso:Validade"], "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var validade) || validade < hoje)
        {
            return null;
        }

        return new TermoVigenteDTO(versao, validade);
    }
}

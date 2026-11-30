using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;

namespace IlumineEduca_backend.Services;

public class AuthService
{
    private readonly IlumineEducaContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;
    private readonly PasswordHasher<Responsavel> _passwordHasher = new();

    public AuthService(
        IlumineEducaContext context,
        IConfiguration configuration, ILogger<AuthService> logger)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> LoginAsync(LoginDTO dto, CancellationToken cancellationToken = default)
    {
        string email = dto.Email.Trim().ToLowerInvariant();

        var responsavel = await _context.Set<Responsavel>()
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Email == email, cancellationToken);

        if (responsavel == null)
        {
            return null;
        }

        PasswordVerificationResult resultado;

        try
        {
            resultado = _passwordHasher.VerifyHashedPassword(
                responsavel,
                responsavel.Senha,
                dto.Senha
            );
        }
        catch (FormatException)
        {
            _logger.LogWarning("Formato inválido no hash de senha armazenado.");
            return null;
        }

        if (resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            await AtualizarHashAsync(responsavel, dto.Senha, cancellationToken);
        }

        return GerarToken(responsavel);
    }

    private async Task AtualizarHashAsync(Responsavel responsavel, string senha, CancellationToken cancellationToken)
    {
        var hashAnterior = responsavel.Senha;
        var novoHash = _passwordHasher.HashPassword(responsavel, senha);

        try
        {
            // A comparação binária evita substituir outro valor quando o banco usa collation sem distinção de caixa.
            await _context.Responsavels
                .Where(r => r.Id == responsavel.Id &&
                    EF.Functions.Collate(r.Senha, "Latin1_General_100_BIN2") == hashAnterior)
                .ExecuteUpdateAsync(alteracoes => alteracoes.SetProperty(r => r.Senha, novoHash), cancellationToken);
        }
        catch (SqlException erro)
        {
            _logger.LogWarning("Falha ao atualizar o hash de senha. Código SQL: {CodigoSql}.", erro.Number);
        }
    }

    private string GerarToken(Responsavel responsavel)
    {
        var claims = new[]
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                responsavel.Id.ToString()
            ),
            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()
            )
        };

        var chave = new SymmetricSecurityKey(
            Convert.FromBase64String(
                _configuration["Jwt:Key"]!
            )
        );

        var credenciais = new SigningCredentials(
            chave,
            SecurityAlgorithms.HmacSha256
        );

        var token = new JwtSecurityToken(
            issuer: "IlumineEduca",
            audience: "IlumineEducaFrontend",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credenciais
        );

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }
}

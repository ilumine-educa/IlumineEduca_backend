using Microsoft.EntityFrameworkCore;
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

    public AuthService(
        IlumineEducaContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<string?> LoginAsync(LoginDTO dto)
    {
        string email = dto.Email.Trim().ToLowerInvariant();

        var responsavel = await _context.Set<Responsavel>()
            .FirstOrDefaultAsync(r => r.Email == email);

        if (responsavel == null)
        {
            return null;
        }

        var passwordHasher = new PasswordHasher<Responsavel>();

        PasswordVerificationResult resultado;

        try
        {
            resultado = passwordHasher.VerifyHashedPassword(
                responsavel,
                responsavel.Senha,
                dto.Senha
            );
        }
        catch (FormatException)
        {
            return null;
        }

        if (resultado == PasswordVerificationResult.Failed)
        {
            return null;
        }

        return GerarToken(responsavel);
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

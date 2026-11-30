using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;
using Microsoft.Data.SqlClient;

namespace IlumineEduca_backend.Services;

public class ResponsavelService
{
    private readonly IlumineEducaContext _context;
    private readonly PasswordHasher<Responsavel> _passwordHasher;

    private readonly ILogger<ResponsavelService> _logger;

    public ResponsavelService(IlumineEducaContext context, ILogger<ResponsavelService> logger)
    {
        _context = context;
        _logger = logger;
        _passwordHasher = new PasswordHasher<Responsavel>();
    }

    public async Task<int?> CadastrarAsync(CadastroResponsavelDTO dto)
    {
        string email = dto.Email.Trim().ToLowerInvariant();

        bool emailExiste = await _context.Set<Responsavel>()
            .AnyAsync(r => r.Email == email);

        if (emailExiste)
        {
            return null;
        }

        var responsavel = new Responsavel
        {
            Nome = dto.Nome.Trim(),
            Email = email,
            DataCriacao = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        responsavel.Senha = _passwordHasher.HashPassword(
            responsavel, dto.Senha
        );

        _context.Set<Responsavel>().Add(responsavel);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException erro) when (EhConflitoDeUnicidade(erro))
        {
            _context.Entry(responsavel).State = EntityState.Detached;
            _logger.LogWarning("Conflito de unicidade ao persistir um cadastro simultâneo.");
            return null;
        }

        return responsavel.Id;
    }

    // Consultar perfil do responsável
    public async Task<PerfilResponsavelDTO?> ConsultarPerfilAsync(
        int responsavelId)
    {
        return await _context.Set<Responsavel>()
            .AsNoTracking()
            .Where(r => r.Id == responsavelId)
            .Select(r => new PerfilResponsavelDTO
            {
                Id = r.Id,
                Nome = r.Nome,
                Email = r.Email,
                DataCriacao = r.DataCriacao
            })
            .FirstOrDefaultAsync();
    }

    public async Task<(PerfilResponsavelDTO? Perfil, bool EmailEmUso)>
    AtualizarPerfilAsync(
        int responsavelId,
        AtualizarResponsavelDTO dto)
    {
        var responsavel = await _context.Set<Responsavel>()
            .FirstOrDefaultAsync(r => r.Id == responsavelId);

        if (responsavel == null)
        {
            return (null, false);
        }

        string email = dto.Email.Trim().ToLowerInvariant();

        bool emailExiste = await _context.Set<Responsavel>()
            .AnyAsync(r => r.Email == email
                        && r.Id != responsavelId);

        if (emailExiste)
        {
            return (null, true);
        }

        responsavel.Nome = dto.Nome.Trim();
        responsavel.Email = email;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException erro) when (EhConflitoDeUnicidade(erro))
        {
            _logger.LogWarning("Conflito de unicidade ao persistir uma atualização de responsável.");
            return (null, true);
        }

        return (new PerfilResponsavelDTO
        {
            Id = responsavel.Id,
            Nome = responsavel.Nome,
            Email = responsavel.Email,
            DataCriacao = responsavel.DataCriacao
        }, false);
    }

    private static bool EhConflitoDeUnicidade(DbUpdateException erro) =>
        erro.InnerException is SqlException { Number: 2601 or 2627 };
}
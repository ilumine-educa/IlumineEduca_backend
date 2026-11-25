using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Models;

namespace IlumineEduca_backend.Services;

public class ResponsavelService
{
    private readonly IlumineEducaContext _context;
    private readonly PasswordHasher<Responsavel> _passwordHasher;

    public ResponsavelService(IlumineEducaContext context)
    {
        _context = context;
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

        await _context.SaveChangesAsync();

        return responsavel.Id;
    }
}

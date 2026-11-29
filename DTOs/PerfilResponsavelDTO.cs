namespace IlumineEduca_backend.DTOs;

public class PerfilResponsavelDTO
{
    public int Id { get; set; }

    public string Nome { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public DateOnly DataCriacao { get; set; }
}
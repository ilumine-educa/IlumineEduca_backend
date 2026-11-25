using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs;

public class CadastroResponsavelDTO
{
    [Required]
    [StringLength(100)]
    public string Nome { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 12)]
    public string Senha { get; set; } = string.Empty;
}

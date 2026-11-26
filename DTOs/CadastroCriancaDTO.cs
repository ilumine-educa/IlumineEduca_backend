using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs;

public class CadastroCriancaDTO
{
    [Required]
    [StringLength(100)]
    public string NomeCompleto { get; set; } = string.Empty;

    [Required]
    public DateOnly? DataNascimento { get; set; }

    [StringLength(100)]
    public string? Gosto { get; set; }

    public TimeOnly TempoIntervalo { get; set; } =
        new TimeOnly(0, 15);
}

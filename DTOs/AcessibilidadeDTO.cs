using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs;

public class AcessibilidadeDTO
{
    [Required]
    public bool? FonteAmpliada { get; set; }

    [Required]
    public bool? DarkMode { get; set; }

    [Required]
    public bool? CoresQuentes { get; set; }

    [Required]
    public bool? Audio { get; set; }
}

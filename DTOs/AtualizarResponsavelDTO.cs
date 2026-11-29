using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs
{
    public class AtualizarResponsavelDTO
    {
        [Required]
        [StringLength(100)]
        public string Nome { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(254)]
        public string Email { get; set; } = string.Empty;
    }
}
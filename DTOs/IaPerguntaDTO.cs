using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs
{
    public class IaPerguntaDTO
    {
        [Required(ErrorMessage = "A mensagem é obrigatória.")]
        [StringLength(1000, MinimumLength = 1,
            ErrorMessage = "A mensagem deve ter entre 1 e 1000 caracteres.")]
        public string Mensagem { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int? CriancaId { get; set; }
    }
}

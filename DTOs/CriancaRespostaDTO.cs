namespace IlumineEduca_backend.DTOs;

public class CriancaRespostaDTO
{
    public int Id { get; set; }

    public string NomeCompleto { get; set; } = string.Empty;

    public DateOnly DataNascimento { get; set; }

    public string? Gosto { get; set; }

    public int Idade { get; set; }

    public TimeOnly TempoIntervalo { get; set; }

    public DateOnly DataCriacaoPerfil { get; set; }
}

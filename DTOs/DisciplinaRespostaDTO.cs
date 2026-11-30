namespace IlumineEduca_backend.DTOs;

public class DisciplinaRespostaDTO
{
    public int Id { get; set; }

    public string Nome { get; set; } = string.Empty;

    public string Descricao { get; set; } = string.Empty;

    public int QuantidadeFases { get; set; }
}

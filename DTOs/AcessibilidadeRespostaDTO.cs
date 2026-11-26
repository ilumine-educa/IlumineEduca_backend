namespace IlumineEduca_backend.DTOs;

public class AcessibilidadeRespostaDTO
{
    public int Id { get; set; }

    public bool FonteAmpliada { get; set; }

    public bool DarkMode { get; set; }

    public bool CoresQuentes { get; set; }

    public bool Audio { get; set; }

    public DateOnly DataMudanca { get; set; }

    public int CriancaId { get; set; }
}

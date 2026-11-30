namespace IlumineEduca_backend.DTOs;

public sealed record AtividadeRespostaDTO(
    int Id,
    int FaseId,
    int DisciplinaId,
    int? CriancaId,
    string Nome,
    string Habilidade,
    string Descricao,
    TimeOnly DuracaoMinutos,
    string NivelDificuldade);

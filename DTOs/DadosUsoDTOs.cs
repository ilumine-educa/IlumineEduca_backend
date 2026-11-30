using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs;

public sealed class RegistrarDadosUsoDTO
{
    [Range(1, int.MaxValue)]
    public int AtividadeId { get; init; }

    [Required, StringLength(10)]
    public string NivelJogado { get; init; } = string.Empty;

    [Required, Range(0, int.MaxValue)]
    public int? QuantidadeFasesDesbloqueadas { get; init; }

    [Required]
    public DateTimeOffset? InicioAtividade { get; init; }

    [Required]
    public DateTimeOffset? FimAtividade { get; init; }

    public TimeOnly Pausas { get; init; }
}

public sealed record DadosUsoRespostaDTO(
    int Id,
    int CriancaId,
    int AtividadeId,
    string Atividade,
    int FaseId,
    int DisciplinaId,
    string NivelJogado,
    int QuantidadeFasesDesbloqueadas,
    DateTime InicioAtividade,
    DateTime FimAtividade,
    TimeOnly Pausas,
    TimeOnly TempoUso);

public sealed record HistoricoDadosUsoDTO(
    IReadOnlyList<DadosUsoRespostaDTO> Itens,
    int Pagina,
    int TamanhoPagina,
    bool TemMais);

public sealed record ResumoUsoDTO(
    long TentativasConcluidas,
    int AtividadesConcluidas,
    long TempoUsoTotalSegundos);

public sealed record ProgressoDisciplinaDTO(int DisciplinaId, string Nome, ResumoUsoDTO Resumo);
public sealed record ProgressoFaseDTO(int FaseId, string Nome, int DisciplinaId, ResumoUsoDTO Resumo);
public sealed record UsoPorNivelDTO(string NivelJogado, long TentativasConcluidas);
public sealed record AtividadeConcluidaDTO(int AtividadeId, string Nome, int FaseId, int DisciplinaId);

public sealed record ProgressoCriancaDTO(
    int CriancaId,
    ResumoUsoDTO Resumo,
    IReadOnlyList<AtividadeConcluidaDTO> AtividadesConcluidas,
    IReadOnlyList<ProgressoDisciplinaDTO> PorDisciplina,
    IReadOnlyList<ProgressoFaseDTO> PorFase,
    IReadOnlyList<UsoPorNivelDTO> PorNivel);

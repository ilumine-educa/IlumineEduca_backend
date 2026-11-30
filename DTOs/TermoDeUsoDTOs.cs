using System.ComponentModel.DataAnnotations;

namespace IlumineEduca_backend.DTOs;

public sealed class RegistrarAceiteTermoDTO
{
    [Required, Range(typeof(decimal), "0.01", "999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? VersaoConsentimento { get; init; }

    [Required]
    public bool? Aceita { get; init; }
}

public sealed record TermoVigenteDTO(decimal VersaoConsentimento, DateOnly ValidadeConsentimento);

public sealed record AceiteTermoDTO(
    int Id,
    decimal VersaoConsentimento,
    bool AceitacaoResponsavel,
    DateOnly DataConsentimento,
    DateOnly ValidadeConsentimento);

public sealed record TermosDeUsoRespostaDTO(
    TermoVigenteDTO? TermoVigente,
    IReadOnlyList<AceiteTermoDTO> Aceites);

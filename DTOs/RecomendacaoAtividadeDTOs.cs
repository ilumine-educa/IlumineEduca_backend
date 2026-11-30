using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace IlumineEduca_backend.DTOs;

public sealed class SolicitarRecomendacaoAtividadeDTO
{
    [Range(1, int.MaxValue), JsonNumberHandling(JsonNumberHandling.Strict)]
    public required int CriancaId { get; init; }

    [Range(1, int.MaxValue), JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? DisciplinaId { get; init; }
}

public sealed record RecomendacaoAtividadeRespostaDTO(
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int AtividadeId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int FaseId,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int DisciplinaId,
    string NomeAtividade,
    string? NivelDificuldade,
    string Justificativa,
    OrigemRecomendacao OrigemRecomendacao);

[JsonConverter(typeof(JsonStringEnumConverter<OrigemRecomendacao>))]
public enum OrigemRecomendacao
{
    [JsonStringEnumMemberName("ia")]
    Ia,
    [JsonStringEnumMemberName("regras")]
    Regras
}

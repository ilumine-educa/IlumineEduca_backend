using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Infrastructure;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/ia")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecomendacaoAtividadeController(RecomendacaoAtividadeService service) : ControllerBase
{
    [HttpPost("recomendar-atividade")]
    [EnableRateLimiting(ProtecaoHttp.LimiteIA)]
    [EndpointSummary("Sugere uma atividade educacional disponível para a criança.")]
    [EndpointDescription("Requer habilitação explícita e uma conta de demonstração autorizada. Informe a criança do responsável autenticado e, opcionalmente, uma disciplina. A sugestão preserva o progresso.")]
    [ProducesResponseType<RecomendacaoAtividadeRespostaDTO>(200, "application/json", Description = "Sugestão com origem ia ou regras. Nível de dificuldade ausente é retornado como null.")]
    [ProducesResponseType(204, Description = "Nenhuma atividade elegível para a criança no recorte solicitado, inclusive se a disciplina informada não existe.")]
    [ProducesResponseType<ValidationProblemDetails>(400, Description = "Corpo inválido ou identificadores fora do intervalo de inteiros positivos.")]
    [ProducesResponseType(401)]
    [ProducesResponseType<ProblemDetails>(404, Description = "Criança inexistente ou fora da conta autenticada, conta fora da lista de demonstração ou rota desabilitada.")]
    [ProducesResponseType(415, Description = "Tipo de conteúdo incompatível. Envie JSON.")]
    [ProducesResponseType(typeof(void), 429, Description = "Limite individual ou global compartilhado com /api/ia/perguntar.")]
    [ProducesResponseType(typeof(void), 500, Description = "Falha interna, incluindo falha de acesso ao banco.")]
    public async Task<ActionResult<RecomendacaoAtividadeRespostaDTO>> Recomendar(
        [FromBody] SolicitarRecomendacaoAtividadeDTO dto, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var (criancaEncontrada, recomendacao) = await service.RecomendarAsync(
            dto.CriancaId, dto.DisciplinaId, responsavelId, cancellationToken);

        if (!criancaEncontrada)
        {
            return NotFound();
        }

        return recomendacao is null ? NoContent() : Ok(recomendacao);
    }
}

internal sealed class OcultarRecomendacaoAtividade : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        var controller = feature.Controllers.FirstOrDefault(tipo => tipo.AsType() == typeof(RecomendacaoAtividadeController));
        if (controller is not null)
        {
            feature.Controllers.Remove(controller);
        }
    }
}

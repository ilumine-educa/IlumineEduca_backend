using System.ComponentModel.DataAnnotations;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/atividade")]
public sealed class AtividadeController(AtividadeService service) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Listar atividades disponíveis")]
    [EndpointDescription("Sem criancaId, retorna o catálogo geral. Com criancaId, inclui as atividades do perfil próprio.")]
    [ProducesResponseType(typeof(List<AtividadeRespostaDTO>), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public Task<IActionResult> Listar(
        [FromQuery, Range(1, int.MaxValue)] int? criancaId, CancellationToken cancellationToken)
    {
        return ListarCatalogo(criancaId, null, cancellationToken);
    }

    [HttpGet("fase/{faseId:int}")]
    [EndpointSummary("Listar atividades de uma fase")]
    [ProducesResponseType(typeof(List<AtividadeRespostaDTO>), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public Task<IActionResult> ListarPorFase(int faseId,
        [FromQuery, Range(1, int.MaxValue)] int? criancaId, CancellationToken cancellationToken)
    {
        return ListarCatalogo(criancaId, faseId, cancellationToken);
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("Consultar uma atividade")]
    [ProducesResponseType(typeof(AtividadeRespostaDTO), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Consultar(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var atividade = await service.ConsultarAsync(id, responsavelId, cancellationToken);
        return atividade == null
            ? NotFound(new MensagemRespostaDTO { Mensagem = "Atividade não encontrada." })
            : Ok(atividade);
    }

    private async Task<IActionResult> ListarCatalogo(int? criancaId, int? faseId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var atividades = await service.ListarAsync(responsavelId, criancaId, faseId, cancellationToken);
        return atividades == null
            ? NotFound(new MensagemRespostaDTO { Mensagem = "Perfil infantil ou fase não encontrados." })
            : Ok(atividades);
    }
}

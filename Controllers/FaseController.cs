using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/fase")]
public class FaseController : ControllerBase
{
    private readonly FaseService _service;

    public FaseController(FaseService service)
    {
        _service = service;
    }

    [HttpGet("/api/disciplina/{disciplinaId:int}/fases")]
    [ProducesResponseType(typeof(List<FaseRespostaDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListarPorDisciplina(
        int disciplinaId, CancellationToken cancellationToken)
    {
        var fases = await _service.ListarPorDisciplinaAsync(
            disciplinaId, cancellationToken);

        if (fases == null)
        {
            return NotFound(new MensagemRespostaDTO { Mensagem = "Disciplina não encontrada." });
        }

        return Ok(fases);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FaseRespostaDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(
        int id, CancellationToken cancellationToken)
    {
        var fase = await _service.ConsultarAsync(id, cancellationToken);
        if (fase == null)
        {
            return NotFound(new MensagemRespostaDTO { Mensagem = "Fase não encontrada." });
        }

        return Ok(fase);
    }
}

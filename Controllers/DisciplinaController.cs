using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/disciplina")]
public class DisciplinaController : ControllerBase
{
    private readonly DisciplinaService _service;

    public DisciplinaController(DisciplinaService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<DisciplinaRespostaDTO>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken)
    {
        var disciplinas = await _service.ListarAsync(cancellationToken);
        return Ok(disciplinas);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DisciplinaRespostaDTO), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(
        int id, CancellationToken cancellationToken)
    {
        var disciplina = await _service.ConsultarAsync(id, cancellationToken);
        if (disciplina == null)
        {
            return NotFound(new MensagemRespostaDTO { Mensagem = "Disciplina não encontrada." });
        }

        return Ok(disciplina);
    }
}

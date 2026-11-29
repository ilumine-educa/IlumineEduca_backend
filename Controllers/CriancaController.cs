using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class CriancaController : ControllerBase
{
    private readonly CriancaService _service;

    public CriancaController(CriancaService service)
    {
        _service = service;
    }

    [HttpPost]
    [ProducesResponseType(typeof(CriancaRespostaDTO),
        StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Cadastrar(
        CadastroCriancaDTO dto)
    {
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var crianca = await _service.CadastrarAsync(
            dto, responsavelId
        );

        if (crianca == null)
        {
            return BadRequest(new
            {
                mensagem = "Informe uma data de nascimento valida, correspondente a uma idade entre 4 e 14 anos."
            });
        }

        return StatusCode(201, crianca);
    }

    [HttpGet]
    [ProducesResponseType(typeof(List<CriancaRespostaDTO>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Listar()
    {
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var criancas = await _service.ListarAsync(
            responsavelId
        );

        return Ok(criancas);
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using IlumineEduca_backend.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ResponsavelController : ControllerBase
{
    private readonly ResponsavelService _service;

    public ResponsavelController(ResponsavelService service)
    {
        _service = service;
    }

    [HttpPost("cadastro")]
    [EnableRateLimiting(ProtecaoHttp.LimiteCadastro)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(CadastroResponsavelRespostaDTO),
    StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails),
    StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(MensagemRespostaDTO),
    StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cadastrar(
        CadastroResponsavelDTO dto)
    {
        int? id = await _service.CadastrarAsync(dto);

        if (id == null)
        {
            return Conflict(new
            {
                mensagem = "Este e-mail ja esta cadastrado."
            });
        }

        return StatusCode(201, new
        {
            mensagem = "Responsavel cadastrado com sucesso!",
            id = id
        });
    }

    // Consultar perfil do responsável autenticado
    [Authorize]
    [HttpGet("perfil")]
    [ProducesResponseType(typeof(PerfilResponsavelDTO), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> ConsultarPerfil()
    {
        string? idClaim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!int.TryParse(idClaim, out int responsavelId)
            || responsavelId <= 0)
        {
            return Unauthorized(new
            {
                mensagem = "Responsavel nao identificado."
            });
        }

        var perfil = await _service.ConsultarPerfilAsync(
            responsavelId
        );

        if (perfil == null)
        {
            return NotFound(new
            {
                mensagem = "Responsavel nao encontrado."
            });
        }

        return Ok(perfil);
    }

    [Authorize]
    [HttpPut("perfil")]
    [ProducesResponseType(typeof(PerfilResponsavelDTO), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 409)]
    public async Task<IActionResult> AtualizarPerfil(
    AtualizarResponsavelDTO dto)
    {
        string? idClaim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!int.TryParse(idClaim, out int responsavelId)
            || responsavelId <= 0)
        {
            return Unauthorized(new
            {
                mensagem = "Responsavel nao identificado."
            });
        }

        var resultado = await _service.AtualizarPerfilAsync(
            responsavelId, dto);

        if (resultado.EmailEmUso)
        {
            return Conflict(new
            {
                mensagem = "Este e-mail ja esta cadastrado."
            });
        }

        if (resultado.Perfil == null)
        {
            return NotFound(new
            {
                mensagem = "Responsavel nao encontrado."
            });
        }

        return Ok(resultado.Perfil);
    }
}
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/crianca/{criancaId:int}/acessibilidade")]
public class AcessibilidadeController : ControllerBase
{
    private readonly AcessibilidadeService _service;

    public AcessibilidadeController(
        AcessibilidadeService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Consultar(int criancaId)
    {
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var resultado = await _service.ConsultarAsync(
            criancaId, responsavelId);

        if (resultado == null)
        {
            return NotFound(new
            {
                mensagem = "Configuracoes nao encontradas."
            });
        }

        return Ok(resultado);
    }

    [HttpPut]
    public async Task<IActionResult> Salvar(
        int criancaId, AcessibilidadeDTO dto)
    {
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int responsavelId) || responsavelId <= 0)
        {
            return Unauthorized();
        }

        var resultado = await _service.SalvarAsync(
            criancaId, responsavelId, dto);

        if (resultado == null)
        {
            return NotFound(new
            {
                mensagem = "Crianca nao encontrada."
            });
        }

        return Ok(resultado);
    }
}

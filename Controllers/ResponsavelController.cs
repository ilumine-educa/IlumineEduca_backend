using Microsoft.AspNetCore.Mvc;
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
}

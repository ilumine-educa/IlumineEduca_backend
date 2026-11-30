
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using IlumineEduca_backend.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _service;

    public AuthController(AuthService service)
    {
        _service = service;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(ProtecaoHttp.LimiteLogin)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(LoginRespostaDTO), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 401)]
    public async Task<IActionResult> Login(LoginDTO dto, CancellationToken cancellationToken)
    {
        var token = await _service.LoginAsync(dto, cancellationToken);

        if (token == null)
        {
            return Unauthorized(new MensagemRespostaDTO
            {
                Mensagem = "E-mail ou senha incorretos."
            });
        }

        return Ok(new LoginRespostaDTO
        {
            Mensagem = "Login realizado com sucesso!",
            Token = token
        });
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(MeRespostaDTO), 200)]
    [ProducesResponseType(401)]
    public IActionResult Me()
    {
        return Ok(new MeRespostaDTO
        {
            ResponsavelId = User.FindFirst("sub")?.Value
        });
    }
}

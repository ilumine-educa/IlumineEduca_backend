using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/termos-de-uso")]
public sealed class TermoDeUsoController(TermoDeUsoService service) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Consultar a versão vigente e o histórico de aceites do responsável")]
    [ProducesResponseType(typeof(TermosDeUsoRespostaDTO), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Consultar(CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var resultado = await service.ConsultarAsync(responsavelId, cancellationToken);
        return resultado == null ? ResponsavelNaoEncontrado() : Ok(resultado);
    }

    [HttpPost]
    [EndpointSummary("Registrar o aceite expresso da versão vigente")]
    [EndpointDescription("O servidor define a versão, a data de aceite e a validade. O mesmo aceite válido pode ser reenviado.")]
    [ProducesResponseType(typeof(AceiteTermoDTO), 200)]
    [ProducesResponseType(typeof(AceiteTermoDTO), 201)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 409)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 503)]
    public async Task<IActionResult> Registrar(RegistrarAceiteTermoDTO dto, CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        if (dto.Aceita != true)
        {
            ModelState.AddModelError(nameof(dto.Aceita), "O aceite precisa ser explícito.");
        }
        if (!TermoDeUsoService.VersaoValida(dto.VersaoConsentimento!.Value))
        {
            ModelState.AddModelError(nameof(dto.VersaoConsentimento), "Informe uma versão com até duas casas decimais.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var (resultado, aceite) = await service.RegistrarAsync(
            responsavelId, dto.VersaoConsentimento.Value, cancellationToken);
        return resultado switch
        {
            ResultadoAceiteTermo.Criado => StatusCode(StatusCodes.Status201Created, aceite),
            ResultadoAceiteTermo.Repetido => Ok(aceite),
            ResultadoAceiteTermo.NaoEncontrado => ResponsavelNaoEncontrado(),
            ResultadoAceiteTermo.VersaoDiferente =>
                Conflict(new MensagemRespostaDTO { Mensagem = "Consulte a versão vigente antes de aceitar os termos." }),
            _ => StatusCode(503, new MensagemRespostaDTO { Mensagem = "A vigência dos termos ainda não está disponível." })
        };
    }

    private bool TentarObterResponsavel(out int responsavelId) =>
        int.TryParse(User.FindFirst("sub")?.Value, out responsavelId) && responsavelId > 0;

    private NotFoundObjectResult ResponsavelNaoEncontrado() =>
        NotFound(new MensagemRespostaDTO { Mensagem = "Responsável não encontrado." });
}

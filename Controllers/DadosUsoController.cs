using System.ComponentModel.DataAnnotations;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers;

[ApiController]
[Authorize]
[Route("api/crianca/{criancaId:int}")]
public sealed class DadosUsoController(DadosUsoService service) : ControllerBase
{
    [HttpPost("dados-uso")]
    [EndpointSummary("Registrar uma tentativa de atividade concluída")]
    [EndpointDescription("Informe início e fim com fuso horário. O tempo de uso é a duração menos as pausas. Reenvios idênticos retornam o registro original.")]
    [ProducesResponseType(typeof(DadosUsoRespostaDTO), 200)]
    [ProducesResponseType(typeof(DadosUsoRespostaDTO), 201)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 409)]
    public async Task<IActionResult> Registrar(int criancaId, RegistrarDadosUsoDTO dto, CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var (resultado, registro, erro) = await service.RegistrarAsync(criancaId, responsavelId, dto, cancellationToken);
        if (resultado == ResultadoRegistroUso.Invalido)
        {
            ModelState.AddModelError("intervalo", erro!);
            return ValidationProblem(ModelState);
        }

        return resultado switch
        {
            ResultadoRegistroUso.Criado => StatusCode(StatusCodes.Status201Created, registro),
            ResultadoRegistroUso.Repetido => Ok(registro),
            ResultadoRegistroUso.Conflito => Conflict(new MensagemRespostaDTO { Mensagem = erro! }),
            _ => NotFound(new MensagemRespostaDTO { Mensagem = "Perfil infantil ou atividade não encontrados." })
        };
    }

    [HttpGet("dados-uso")]
    [EndpointSummary("Consultar o histórico de utilização")]
    [ProducesResponseType(typeof(HistoricoDadosUsoDTO), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Historico(int criancaId, CancellationToken cancellationToken,
        [FromQuery, Range(1, 1_000_000)] int pagina = 1,
        [FromQuery, Range(1, 100)] int tamanhoPagina = 50)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var historico = await service.ConsultarHistoricoAsync(
            criancaId, responsavelId, pagina, tamanhoPagina, cancellationToken);
        return historico == null ? CriancaNaoEncontrada() : Ok(historico);
    }

    [HttpGet("progresso")]
    [EndpointSummary("Consultar o progresso a partir do histórico de utilização")]
    [EndpointDescription("Agrupa tentativas concluídas por disciplina, fase e nível. O tempo de atividades é somado em segundos inteiros.")]
    [ProducesResponseType(typeof(ProgressoCriancaDTO), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Progresso(int criancaId, CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var progresso = await service.ConsultarProgressoAsync(criancaId, responsavelId, cancellationToken);
        return progresso == null ? CriancaNaoEncontrada() : Ok(progresso);
    }

    private bool TentarObterResponsavel(out int responsavelId) =>
        int.TryParse(User.FindFirst("sub")?.Value, out responsavelId) && responsavelId > 0;

    private NotFoundObjectResult CriancaNaoEncontrada() =>
        NotFound(new MensagemRespostaDTO { Mensagem = "Criança não encontrada." });
}

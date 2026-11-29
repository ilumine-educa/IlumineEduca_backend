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

    [HttpGet("{id:int}")]
    [EndpointSummary("Consultar o perfil de uma criança do responsável")]
    [ProducesResponseType(typeof(CriancaRespostaDTO), 200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Consultar(int id)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var crianca = await _service.ConsultarAsync(id, responsavelId);
        return crianca == null ? CriancaNaoEncontrada() : Ok(crianca);
    }

    [HttpPut("{id:int}")]
    [EndpointSummary("Atualizar o perfil de uma criança do responsável")]
    [EndpointDescription("Envie o perfil completo. A idade válida vai de 4 a 14 anos. O intervalo padrão é 00:15:00.")]
    [ProducesResponseType(typeof(CriancaRespostaDTO), 200)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    public async Task<IActionResult> Atualizar(int id, CadastroCriancaDTO dto, CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var (crianca, idadeInvalida) = await _service.AtualizarAsync(id, responsavelId, dto, cancellationToken);
        if (idadeInvalida)
        {
            ModelState.AddModelError(nameof(dto.DataNascimento),
                "Informe uma data de nascimento válida, correspondente a uma idade entre 4 e 14 anos.");
            return ValidationProblem(ModelState);
        }

        return crianca == null ? CriancaNaoEncontrada() : Ok(crianca);
    }

    [HttpDelete("{id:int}")]
    [EndpointSummary("Excluir um perfil infantil sem registros dependentes")]
    [ProducesResponseType(204)]
    [ProducesResponseType(401)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 404)]
    [ProducesResponseType(typeof(MensagemRespostaDTO), 409)]
    public async Task<IActionResult> Excluir(int id, CancellationToken cancellationToken)
    {
        if (!TentarObterResponsavel(out var responsavelId))
        {
            return Unauthorized();
        }

        var resultado = await _service.ExcluirAsync(id, responsavelId, cancellationToken);
        return resultado switch
        {
            ResultadoExclusaoCrianca.Excluida => NoContent(),
            ResultadoExclusaoCrianca.PossuiDependencias => Conflict(new MensagemRespostaDTO
            {
                Mensagem = "O perfil possui configurações de acessibilidade, atividades ou dados de uso vinculados."
            }),
            _ => CriancaNaoEncontrada()
        };
    }

    private bool TentarObterResponsavel(out int responsavelId) =>
        int.TryParse(User.FindFirst("sub")?.Value, out responsavelId) && responsavelId > 0;

    private NotFoundObjectResult CriancaNaoEncontrada() =>
        NotFound(new MensagemRespostaDTO { Mensagem = "Criança não encontrada." });
}

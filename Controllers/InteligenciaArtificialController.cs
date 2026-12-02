using Microsoft.AspNetCore.RateLimiting;
using Azure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Infrastructure;
using IlumineEduca_backend.Services;
using System.Text.Json;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/ia")]
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class InteligenciaArtificialController : ControllerBase
    {
        private readonly InteligenciaArtificialService _service;
        private readonly ContextoEducacionalLumeService _contextoEducacional;
        private readonly AcessoIa _acessoIa;
        private readonly ILogger<InteligenciaArtificialController> _logger;

        public InteligenciaArtificialController(
            InteligenciaArtificialService service,
            ContextoEducacionalLumeService contextoEducacional,
            AcessoIa acessoIa,
            ILogger<InteligenciaArtificialController> logger)
        {
            _service = service;
            _contextoEducacional = contextoEducacional;
            _acessoIa = acessoIa;
            _logger = logger;
        }

        [HttpPost("perguntar")]
        [EndpointSummary("Enviar uma pergunta ao Lume")]
        [EndpointDescription("Requer IA habilitada, JWT válido de responsável e conta na lista autorizada por padrão. " +
            "Com IA__AllowAllAuthenticated=true, a lista deixa de ser exigida nesta operação. Informe criancaId (inteiro positivo) para personalizar " +
            "a resposta com o contexto educacional mínimo de uma criança do responsável identificado pelo JWT. " +
            "Omitir criancaId ou enviar null mantém a pergunta sem personalização. " +
            "Com a IA desabilitada, uma requisição autenticada e válida recebe 404.")]
        [EnableRateLimiting(ProtecaoHttp.LimiteIA)]
        [ProducesResponseType(typeof(void), 429, Description = "Cota individual ou global compartilhada com /api/ia/recomendar-atividade.")]
        [ProducesResponseType(typeof(IaRespostaDTO), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(401)]
        [ProducesResponseType(404)]
        [ProducesResponseType(415)]
        [ProducesResponseType(typeof(void), 500, Description = "Falha interna, como indisponibilidade do banco ao consultar o contexto.")]
        [ProducesResponseType<MensagemRespostaDTO>(502, "application/json")]
        [ProducesResponseType<MensagemRespostaDTO>(503, "application/json")]
        [ProducesResponseType<MensagemRespostaDTO>(504, "application/json")]
        public async Task<ActionResult<IaRespostaDTO>> Perguntar(
            [FromBody] IaPerguntaDTO dto,
            CancellationToken cancellationToken)
        {
            if (!_acessoIa.Habilitada)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(dto.Mensagem))
            {
                return BadRequest(new
                {
                    mensagem = "Informe uma mensagem válida."
                });
            }

            if (!int.TryParse(User.FindFirst("sub")?.Value, out var responsavelId) || responsavelId <= 0)
            {
                return Unauthorized();
            }

            ContextoEducacionalLume? contexto = null;
            if (dto.CriancaId is int criancaId)
            {
                contexto = await _contextoEducacional.ConstruirAsync(criancaId, responsavelId, cancellationToken);
                if (contexto is null)
                {
                    return NotFound();
                }
            }

            try
            {
                var resposta = await _service.PerguntarAsync(dto.Mensagem, contexto, cancellationToken);

                return Ok(resposta);
            }


            catch (ConteudoBloqueadoException)
            {
                return BadRequest(new
                {
                    mensagem = "Por segurança, não foi possível processar esta mensagem. Evite compartilhar dados pessoais. Se precisar de ajuda com uma situação preocupante, procure um adulto de confiança."
                });
            }

            catch (ProvedorIaIndisponivelException)
            {
                return StatusCode(503, new { mensagem = "Serviço de IA indisponível." });
            }
            catch (AuthenticationFailedException)
            {
                _logger.LogWarning("Credencial do Lume indisponível.");
                return StatusCode(503, new
                {
                    mensagem = "Serviço de IA indisponível."
                });
            }
            catch (HttpRequestException erro)
            {
                _logger.LogWarning("Falha HTTP do Lume. Status remoto: {StatusRemoto}.", (int?)erro.StatusCode);
                return StatusCode(502, new
                {
                    mensagem = "Não foi possível comunicar com o Lume."
                });
            }
            catch (InvalidOperationException)
            {
                _logger.LogWarning("O Lume não teve uma resposta completa ou configuração válida.");
                return StatusCode(502, new
                {
                    mensagem = "Não foi possível gerar uma resposta válida."
                });
            }
            catch (JsonException)
            {
                _logger.LogWarning("O Lume retornou um JSON inválido ou incompatível.");
                return StatusCode(502, new
                {
                    mensagem = "Resposta inválida do serviço de IA."
                });
            }
            catch (IOException)
            {
                _logger.LogWarning("Falha ao ler a resposta do Lume.");
                return StatusCode(502, new
                {
                    mensagem = "Não foi possível comunicar com o Lume."
                });
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Tempo limite esgotado ao consultar o Lume.");
                return StatusCode(504, new
                {
                    mensagem = "O Lume demorou muito para responder."
                });
            }
        }
    }
}

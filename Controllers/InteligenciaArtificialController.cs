using Microsoft.AspNetCore.RateLimiting;
using Azure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using IlumineEduca_backend.DTOs;
using IlumineEduca_backend.Services;
using System.Text.Json;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/ia")]
    [Authorize]
    public class InteligenciaArtificialController : ControllerBase
    {
        private readonly InteligenciaArtificialService _service;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<InteligenciaArtificialController> _logger;

        public InteligenciaArtificialController(
            InteligenciaArtificialService service,
            IWebHostEnvironment environment,
            ILogger<InteligenciaArtificialController> logger)
        {
            _service = service;
            _environment = environment;
            _logger = logger;
        }

        [HttpPost("perguntar")]
        [EnableRateLimiting("LimiteIA")]
        [ProducesResponseType(429)]
        [ProducesResponseType(typeof(IaRespostaDTO), 200)]
        [ProducesResponseType(400)]
        [ProducesResponseType(401)]
        [ProducesResponseType(404)]
        [ProducesResponseType(502)]
        [ProducesResponseType(503)]
        [ProducesResponseType(504)]
        public async Task<ActionResult<IaRespostaDTO>> Perguntar(
            [FromBody] IaPerguntaDTO dto,
            CancellationToken cancellationToken)
        {
            // Liberar inicialmente apenas em desenvolvimento
            if (!_environment.IsDevelopment())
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

            try
            {
                var resposta = await _service.PerguntarAsync(
                    dto, cancellationToken);

                return Ok(resposta);
            }


            catch (ConteudoBloqueadoException)
            {
                return BadRequest(new
                {
                    mensagem = "Por segurança, não foi possível processar esta mensagem. Evite compartilhar dados pessoais. Se precisar de ajuda com uma situação preocupante, procure um adulto de confiança."
                });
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

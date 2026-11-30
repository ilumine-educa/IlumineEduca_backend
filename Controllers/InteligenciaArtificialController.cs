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

        public InteligenciaArtificialController(
            InteligenciaArtificialService service,
            IWebHostEnvironment environment)
        {
            _service = service;
            _environment = environment;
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
                return StatusCode(503, new
                {
                    mensagem = "Serviço de IA indisponível."
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, new
                {
                    mensagem = "Não foi possível comunicar com o Lume."
                });
            }
            catch (InvalidOperationException)
            {
                return StatusCode(502, new
                {
                    mensagem = "Não foi possível gerar uma resposta válida."
                });
            }
            catch (JsonException)
            {
                return StatusCode(502, new
                {
                    mensagem = "Resposta inválida do serviço de IA."
                });
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(504, new
                {
                    mensagem = "O Lume demorou muito para responder."
                });
            }
        }
    }
}

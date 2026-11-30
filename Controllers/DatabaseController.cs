
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DatabaseController : ControllerBase
    {
        private readonly IlumineEducaContext _context;
        private readonly ILogger<DatabaseController> _logger;

        public DatabaseController(IlumineEducaContext context, ILogger<DatabaseController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet("teste")]
        [ProducesResponseType(typeof(DatabaseRespostaDTO),
            StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(DatabaseRespostaDTO),
            StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> TestarConexao()
        {
            try
            {
                await _context.Database.OpenConnectionAsync();
                await _context.Database.CloseConnectionAsync();

                return Ok(new DatabaseRespostaDTO
                {
                    Conectado = true,
                    Mensagem = "Conexao realizada com sucesso!"
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Falha na verificação de conexão com o banco. Tipo técnico: {TipoFalha}.", ex.GetType().Name);

                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new DatabaseRespostaDTO
                    {
                        Conectado = false,
                        Mensagem = "Erro ao conectar ao banco de dados."
                    });
            }
        }
    }
}

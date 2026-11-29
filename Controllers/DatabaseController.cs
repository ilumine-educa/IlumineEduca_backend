
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.DTOs;
using System.Diagnostics;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DatabaseController : ControllerBase
    {
        private readonly IlumineEducaContext _context;

        public DatabaseController(IlumineEducaContext context)
        {
            _context = context;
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
                Debug.WriteLine(ex.ToString());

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

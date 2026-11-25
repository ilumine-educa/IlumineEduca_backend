using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IlumineEduca_backend.Data;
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
        public async Task<IActionResult> TestarConexao()
        {
            try
            {
                await _context.Database.OpenConnectionAsync();
                await _context.Database.CloseConnectionAsync();

                return Ok(new
                {
                    conectado = true,
                    mensagem = "Conexao realizada com sucesso!"
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());

                return StatusCode(503, new
                {
                    conectado = false,
                    mensagem = "Erro ao conectar ao banco de dados."
                });
            }
        }
    }
}

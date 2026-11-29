using Microsoft.AspNetCore.Mvc;
using IlumineEduca_backend.DTOs;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StatusController : ControllerBase
    {
        [HttpGet]
        [ProducesResponseType(typeof(StatusRespostaDTO),
            StatusCodes.Status200OK)]
        public IActionResult GetStatus()
        {
            return Ok(new StatusRespostaDTO
            {
                Status = "Online",
                Aplicacao = "Ilumine.Educa",
                Mensagem = "Backend funcionando corretamente!"
            });
        }
    }
}

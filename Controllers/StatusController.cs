using Microsoft.AspNetCore.Mvc;

namespace IlumineEduca_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StatusController : ControllerBase
    {
        [HttpGet]
        public IActionResult GetStatus()
        {
            return Ok(new
            {
                status = "Online",
                aplicacao = "Ilumine.Educa",
                mensagem = "Backend funcionando corretamente!"
            });
        }
    }
}

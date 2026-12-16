using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/saude")]
public class SaudeController : ControllerBase
{
    // Rota anônima de verificação de vida (Etapa 6)
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Get()
    {
        return Ok(new { status = "OK", mensagem = "Oficina Veloce Bike no ar" });
    }
}

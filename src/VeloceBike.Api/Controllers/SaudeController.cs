using Microsoft.AspNetCore.Mvc;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/saude")]
public class SaudeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new { status = "OK", mensagem = "Oficina Veloce Bike no ar" });
    }
}

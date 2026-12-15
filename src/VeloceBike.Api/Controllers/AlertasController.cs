using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

/// <summary>
/// Alertas da tela inicial da Etapa 5: "Itens para Comprar" (estoque
/// crítico, integração com a Etapa 1) e "Bicicleta Parada" (≥ 7 dias).
/// Visível a todos os perfis — é a tela do balcão.
/// </summary>
[ApiController]
[Route("api/alertas")]
public class AlertasController : ControllerBase
{
    private readonly AlertaService _servico;

    public AlertasController(AlertaService servico)
    {
        _servico = servico;
    }

    [HttpGet]
    public async Task<IActionResult> ObterAlertas()
    {
        return Ok(await _servico.ObterAlertasAsync());
    }
}

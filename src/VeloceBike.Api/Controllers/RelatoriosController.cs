using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Helpers;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

/// <summary>
/// Relatórios gerenciais da Etapa 5 (SPEC, seção 5): 3 blocos com filtro
/// de período (de/ate inclusivos, padrão mês corrente). O perfil vem da
/// sessão no servidor (Etapa 6) — o RelatorioService valida Dono e
/// responde 403 para os demais perfis.
/// </summary>
[ApiController]
[Route("api/relatorios")]
public class RelatoriosController : ControllerBase
{
    private readonly RelatorioService _servico;

    public RelatoriosController(RelatorioService servico)
    {
        _servico = servico;
    }

    // Bloco 1 — Faturamento e Descontos
    [HttpGet("faturamento")]
    public async Task<IActionResult> ObterFaturamento(
        [FromQuery] string? de, [FromQuery] string? ate)
    {
        var relatorio = await _servico.ObterFaturamentoAsync(
            Conversores.ConverterData(de), Conversores.ConverterData(ate),
            User.ObterPerfil());
        return Ok(relatorio);
    }

    // Bloco 2 — Prejuízos e Garantias
    [HttpGet("prejuizos-garantias")]
    public async Task<IActionResult> ObterPrejuizosGarantias(
        [FromQuery] string? de, [FromQuery] string? ate)
    {
        var relatorio = await _servico.ObterPrejuizosGarantiasAsync(
            Conversores.ConverterData(de), Conversores.ConverterData(ate),
            User.ObterPerfil());
        return Ok(relatorio);
    }

    // Bloco 3 — Produtividade e Dinheiro Parado
    [HttpGet("produtividade")]
    public async Task<IActionResult> ObterProdutividade(
        [FromQuery] string? de, [FromQuery] string? ate)
    {
        var relatorio = await _servico.ObterProdutividadeAsync(
            Conversores.ConverterData(de), Conversores.ConverterData(ate),
            User.ObterPerfil());
        return Ok(relatorio);
    }
}

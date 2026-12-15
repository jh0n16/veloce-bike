using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

/// <summary>
/// Relatórios gerenciais da Etapa 5 (SPEC, seção 5): 3 blocos com filtro
/// de período (de/ate inclusivos, padrão mês corrente) e acesso
/// exclusivo do perfil Dono — sem login/token na V1, o perfil vem na
/// query string, no mesmo padrão dos demais controllers.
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
        [FromQuery] string? de, [FromQuery] string? ate, [FromQuery] string? perfil)
    {
        var relatorio = await _servico.ObterFaturamentoAsync(
            ConverterData(de), ConverterData(ate), ConverterPerfil(perfil));
        return Ok(relatorio);
    }

    // Bloco 2 — Prejuízos e Garantias
    [HttpGet("prejuizos-garantias")]
    public async Task<IActionResult> ObterPrejuizosGarantias(
        [FromQuery] string? de, [FromQuery] string? ate, [FromQuery] string? perfil)
    {
        var relatorio = await _servico.ObterPrejuizosGarantiasAsync(
            ConverterData(de), ConverterData(ate), ConverterPerfil(perfil));
        return Ok(relatorio);
    }

    // Bloco 3 — Produtividade e Dinheiro Parado
    [HttpGet("produtividade")]
    public async Task<IActionResult> ObterProdutividade(
        [FromQuery] string? de, [FromQuery] string? ate, [FromQuery] string? perfil)
    {
        var relatorio = await _servico.ObterProdutividadeAsync(
            ConverterData(de), ConverterData(ate), ConverterPerfil(perfil));
        return Ok(relatorio);
    }

    // --- Validações da query string ---

    private static DateOnly? ConverterData(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (DateOnly.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ||
            DateOnly.TryParse(valor, new CultureInfo("pt-BR"), DateTimeStyles.None, out data))
        {
            return data;
        }

        throw new ExcecaoRegraDeNegocio(
            $"Data inválida: '{valor}'. Use o formato AAAA-MM-DD.");
    }

    private static Perfil ConverterPerfil(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new ExcecaoRegraDeNegocio(
                "O perfil do usuário é obrigatório (Dono, Atendente ou Mecanico).");
        }

        if (!Enum.TryParse<Perfil>(valor, ignoreCase: true, out var perfil) ||
            !Enum.IsDefined(perfil))
        {
            throw new ExcecaoRegraDeNegocio("Perfil de usuário inválido.");
        }

        return perfil;
    }
}

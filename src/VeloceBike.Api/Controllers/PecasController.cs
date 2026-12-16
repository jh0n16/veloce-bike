using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Dtos;
using VeloceBike.Api.Helpers;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/pecas")]
public class PecasController : ControllerBase
{
    private readonly PecaService _servico;

    public PecasController(PecaService servico)
    {
        _servico = servico;
    }

    [HttpGet]
    public async Task<IActionResult> ObterTodas()
    {
        return Ok(await _servico.ObterTodasAsync());
    }

    [HttpGet("itens-para-comprar")]
    public async Task<IActionResult> ObterItensParaComprar()
    {
        return Ok(await _servico.ObterItensParaComprarAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var peca = await _servico.ObterPorIdAsync(id);
        return peca is null ? NotFound() : Ok(peca);
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(Peca peca)
    {
        var criada = await _servico.CadastrarAsync(peca);
        return CreatedAtAction(nameof(ObterPorId), new { id = criada.Id }, criada);
    }

    [HttpPut("{id:int}/precos")]
    public async Task<IActionResult> AlterarPrecos(int id, PrecosRequest request)
    {
        // Perfil vem da sessão no servidor (Etapa 6)
        await _servico.AlterarPrecosAsync(
            id, request.PrecoCusto, request.PrecoVenda, User.ObterPerfil());
        var peca = await _servico.ObterPorIdAsync(id);
        return Ok(peca);
    }

    [HttpPost("{id:int}/entrada")]
    public async Task<IActionResult> RegistrarEntrada(int id, EntradaRequest request)
    {
        // Perfil vem da sessão no servidor (Etapa 6)
        await _servico.RegistrarEntradaAsync(id, request.Quantidade, User.ObterPerfil(),
            request.NovoPrecoCusto, request.NovoPrecoVenda);
        var peca = await _servico.ObterPorIdAsync(id);
        return Ok(peca);
    }
}

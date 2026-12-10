using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/clientes")]
public class ClientesController : ControllerBase
{
    private readonly ClienteService _servico;

    public ClientesController(ClienteService servico)
    {
        _servico = servico;
    }

    [HttpGet]
    public async Task<IActionResult> ObterTodos()
    {
        return Ok(await _servico.ObterTodosAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var cliente = await _servico.ObterPorIdAsync(id);
        return cliente is null ? NotFound() : Ok(cliente);
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(Cliente cliente)
    {
        var criado = await _servico.CadastrarAsync(cliente);
        return CreatedAtAction(nameof(ObterPorId), new { id = criado.Id }, criado);
    }
}

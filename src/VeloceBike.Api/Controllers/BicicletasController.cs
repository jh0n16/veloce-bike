using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/bicicletas")]
public class BicicletasController : ControllerBase
{
    private readonly BicicletaService _servico;

    public BicicletasController(BicicletaService servico)
    {
        _servico = servico;
    }

    [HttpGet]
    public async Task<IActionResult> ObterTodas()
    {
        return Ok(await _servico.ObterTodasAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id)
    {
        var bicicleta = await _servico.ObterPorIdAsync(id);
        return bicicleta is null ? NotFound() : Ok(bicicleta);
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(Bicicleta bicicleta)
    {
        var criada = await _servico.CadastrarAsync(bicicleta);
        return CreatedAtAction(nameof(ObterPorId), new { id = criada.Id }, criada);
    }
}

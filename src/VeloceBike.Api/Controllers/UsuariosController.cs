using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;

namespace VeloceBike.Api.Controllers;

[ApiController]
[Route("api/usuarios")]
public class UsuariosController : ControllerBase
{
    private readonly AppDbContext _contexto;

    public UsuariosController(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    [HttpGet]
    public async Task<IActionResult> ObterTodos()
    {
        var usuarios = await _contexto.Usuarios
            .OrderBy(u => u.Id)
            .Select(u => new { u.Id, u.Nome, Perfil = u.Perfil.ToString(), u.Ativo })
            .ToListAsync();
        return Ok(usuarios);
    }
}

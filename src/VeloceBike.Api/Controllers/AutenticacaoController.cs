using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeloceBike.Api.Dtos;
using VeloceBike.Api.Helpers;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Api.Controllers;

/// <summary>
/// Login/logout, usuário da sessão e troca de senha (Etapa 6).
/// Autenticação por cookie de sessão (ASP.NET Core Cookie Authentication,
/// sem provedor externo na V1); o perfil e o id do usuário vêm da sessão.
/// </summary>
[ApiController]
[Route("api/autenticacao")]
public class AutenticacaoController : ControllerBase
{
    private readonly AutenticacaoService _servico;

    public AutenticacaoController(AutenticacaoService servico)
    {
        _servico = servico;
    }

    // POST /api/autenticacao/login — única rota anônima junto com /api/saude
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var usuario = await _servico.ValidarLoginAsync(request.Nome, request.Senha);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Name, usuario.Nome),
            new Claim(SessaoAtual.ClaimPerfil, usuario.Perfil.ToString())
        };

        var identidade = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identidade));

        return Ok(new { usuario.Id, usuario.Nome, Perfil = usuario.Perfil.ToString() });
    }

    // POST /api/autenticacao/logout — encerra a sessão atual
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Ok(new { mensagem = "Sessão encerrada." });
    }

    // GET /api/autenticacao/usuario-atual — usuário logado na sessão
    [HttpGet("usuario-atual")]
    public IActionResult UsuarioAtual()
    {
        return Ok(new
        {
            Id = User.ObterUsuarioId(),
            Nome = User.Identity?.Name ?? string.Empty,
            Perfil = User.ObterPerfil().ToString()
        });
    }

    // PUT /api/autenticacao/senha — troca a senha sem derrubar a sessão
    [HttpPut("senha")]
    public async Task<IActionResult> TrocarSenha(TrocarSenhaRequest request)
    {
        await _servico.TrocarSenhaAsync(
            User.ObterUsuarioId(), request.SenhaAtual, request.NovaSenha);

        return Ok(new { mensagem = "Senha alterada com sucesso." });
    }
}

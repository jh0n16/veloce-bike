using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Autenticação da Etapa 6: valida nome + senha (hash SHA-256 do seed)
/// contra a tabela Usuario, bloqueia inativos e implementa a troca de
/// senha exigindo a senha atual (a última utilizada) antes de gravar
/// o novo hash.
/// </summary>
public class AutenticacaoService
{
    private readonly AppDbContext _contexto;

    public AutenticacaoService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    /// <summary>
    /// Valida as credenciais e retorna o usuário autenticado.
    /// Credenciais erradas, usuário inexistente ou inativo lançam
    /// <see cref="ExcecaoCredenciaisInvalidas"/> (HTTP 401).
    /// </summary>
    public async Task<Usuario> ValidarLoginAsync(string? nome, string? senha)
    {
        if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(senha))
        {
            throw new ExcecaoCredenciaisInvalidas("Nome de usuário ou senha inválidos.");
        }

        var hash = BancoSeed.GerarHashSenha(senha);
        var usuario = await _contexto.Usuarios
            .FirstOrDefaultAsync(u => u.Nome == nome);

        if (usuario is null || usuario.Senha != hash)
        {
            throw new ExcecaoCredenciaisInvalidas("Nome de usuário ou senha inválidos.");
        }

        if (!usuario.Ativo)
        {
            throw new ExcecaoCredenciaisInvalidas(
                "Usuário inativo. Contate o administrador do sistema.");
        }

        return usuario;
    }

    /// <summary>
    /// Troca a senha do usuário: confere a senha atual (403 se errada),
    /// valida a nova senha (mínimo 4 caracteres e diferente da atual,
    /// 400) e grava o novo hash SHA-256.
    /// </summary>
    public async Task TrocarSenhaAsync(int usuarioId, string? senhaAtual, string? novaSenha)
    {
        var usuario = await _contexto.Usuarios.FindAsync(usuarioId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");

        if (usuario.Senha != BancoSeed.GerarHashSenha(senhaAtual ?? string.Empty))
        {
            throw new ExcecaoNaoAutorizado("Senha atual incorreta.");
        }

        if (string.IsNullOrWhiteSpace(novaSenha) || novaSenha.Length < 4)
        {
            throw new ExcecaoRegraDeNegocio(
                "A nova senha deve ter pelo menos 4 caracteres.");
        }

        if (novaSenha == senhaAtual)
        {
            throw new ExcecaoRegraDeNegocio(
                "A nova senha deve ser diferente da senha atual.");
        }

        usuario.Senha = BancoSeed.GerarHashSenha(novaSenha);
        await _contexto.SaveChangesAsync();
    }
}

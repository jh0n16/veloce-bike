using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

/// <summary>
/// Etapa 6 (TDD): AutenticacaoService — login com hash SHA-256 contra a
/// tabela Usuario (bloqueia inativos) e troca de senha exigindo a senha
/// atual (a última utilizada) com as regras da nova senha.
/// </summary>
public class AutenticacaoServiceTests
{
    private static (AppDbContext Contexto, AutenticacaoService Servico) CriarServico()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();
        BancoSeed.SemearUsuarios(contexto);
        return (contexto, new AutenticacaoService(contexto));
    }

    private static async Task<int> ObterIdAsync(AppDbContext contexto, string nome)
    {
        var usuario = await contexto.Usuarios.FirstAsync(u => u.Nome == nome);
        return usuario.Id;
    }

    // --- Login ---

    [Fact]
    public async Task Login_com_credenciais_validas_retorna_usuario_com_perfil()
    {
        var (_, servico) = CriarServico();

        var usuario = await servico.ValidarLoginAsync("Dono", BancoSeed.SenhaPadrao);

        Assert.True(usuario.Id > 0);
        Assert.Equal("Dono", usuario.Nome);
        Assert.Equal(Perfil.Dono, usuario.Perfil);
        Assert.True(usuario.Ativo);
    }

    [Fact]
    public async Task Login_com_senha_errada_excecao_credenciais_invalidas()
    {
        var (_, servico) = CriarServico();

        await Assert.ThrowsAsync<ExcecaoCredenciaisInvalidas>(() =>
            servico.ValidarLoginAsync("Dono", "senha-errada"));
    }

    [Fact]
    public async Task Login_com_usuario_inexistente_excecao_credenciais_invalidas()
    {
        var (_, servico) = CriarServico();

        await Assert.ThrowsAsync<ExcecaoCredenciaisInvalidas>(() =>
            servico.ValidarLoginAsync("NaoExiste", BancoSeed.SenhaPadrao));
    }

    [Fact]
    public async Task Login_com_usuario_inativo_excecao_credenciais_invalidas()
    {
        var (contexto, servico) = CriarServico();
        var atendente = await contexto.Usuarios.FirstAsync(u => u.Nome == "Atendente");
        atendente.Ativo = false;
        await contexto.SaveChangesAsync();

        await Assert.ThrowsAsync<ExcecaoCredenciaisInvalidas>(() =>
            servico.ValidarLoginAsync("Atendente", BancoSeed.SenhaPadrao));
    }

    // --- Troca de senha ---

    [Fact]
    public async Task Trocar_senha_com_atual_correta_grava_novo_hash()
    {
        var (contexto, servico) = CriarServico();
        var idDono = await ObterIdAsync(contexto, "Dono");

        await servico.TrocarSenhaAsync(idDono, BancoSeed.SenhaPadrao, "5678");

        // Senha antiga deixa de valer e a nova passa a valer
        await Assert.ThrowsAsync<ExcecaoCredenciaisInvalidas>(() =>
            servico.ValidarLoginAsync("Dono", BancoSeed.SenhaPadrao));
        var usuario = await servico.ValidarLoginAsync("Dono", "5678");
        Assert.Equal("Dono", usuario.Nome);
    }

    [Fact]
    public async Task Trocar_senha_com_senha_atual_errada_excecao_nao_autorizado()
    {
        var (contexto, servico) = CriarServico();
        var idDono = await ObterIdAsync(contexto, "Dono");

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            servico.TrocarSenhaAsync(idDono, "senha-errada", "5678"));

        // A senha original continua valendo (nada foi alterado)
        var usuario = await servico.ValidarLoginAsync("Dono", BancoSeed.SenhaPadrao);
        Assert.Equal("Dono", usuario.Nome);
    }

    [Fact]
    public async Task Trocar_senha_com_menos_de_4_caracteres_excecao_regra_de_negocio()
    {
        var (contexto, servico) = CriarServico();
        var idDono = await ObterIdAsync(contexto, "Dono");

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.TrocarSenhaAsync(idDono, BancoSeed.SenhaPadrao, "12"));
    }

    [Fact]
    public async Task Trocar_senha_igual_a_atual_excecao_regra_de_negocio()
    {
        var (contexto, servico) = CriarServico();
        var idDono = await ObterIdAsync(contexto, "Dono");

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.TrocarSenhaAsync(idDono, BancoSeed.SenhaPadrao, BancoSeed.SenhaPadrao));
    }
}

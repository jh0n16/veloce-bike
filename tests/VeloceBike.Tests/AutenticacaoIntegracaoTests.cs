using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VeloceBike.Tests;

/// <summary>
/// Aplicação sob teste com um banco SQLite temporário por execução —
/// evita migrar/semear o veloce_bike.db real da aplicação.
/// </summary>
public class FabricaAplicacaoVeloce : WebApplicationFactory<Program>
{
    private readonly string _arquivoBanco =
        Path.Combine(Path.GetTempPath(), $"veloce_teste_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("BancoSqlite", _arquivoBanco);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        try
        {
            File.Delete(_arquivoBanco);
        }
        catch
        {
            // Banco temporário pode ainda estar em uso — descarte silencioso
        }
    }
}

/// <summary>
/// Etapa 6 (TDD): fluxo HTTP de autenticação por cookie de sessão —
/// login, 401 sem cookie, 403 por perfil ou senha atual errada,
/// troca de senha sem derrubar a sessão e logout.
/// Cada teste recebe sua própria fábrica/banco temporário (isolamento).
/// </summary>
public class AutenticacaoIntegracaoTests : IDisposable
{
    private readonly FabricaAplicacaoVeloce _fabrica = new();

    public void Dispose()
    {
        _fabrica.Dispose();
        GC.SuppressFinalize(this);
    }

    private record RespostaUsuario(int Id, string Nome, string Perfil);

    private async Task<HttpClient> LogarAsync(string nome, string senha)
    {
        var cliente = _fabrica.CreateClient();
        var resposta = await cliente.PostAsJsonAsync(
            "/api/autenticacao/login", new { nome, senha });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return cliente;
    }

    private static async Task<string> LerCorpoAsync(HttpResponseMessage resposta)
    {
        return await resposta.Content.ReadAsStringAsync();
    }

    // --- Login e sessão ---

    [Fact]
    public async Task Login_valido_retorna_200_e_usuario_atual_da_sessao()
    {
        var cliente = await LogarAsync("Dono", "1234");

        var usuario = await cliente.GetFromJsonAsync<RespostaUsuario>(
            "/api/autenticacao/usuario-atual");

        Assert.NotNull(usuario);
        Assert.Equal("Dono", usuario!.Nome);
        Assert.Equal("Dono", usuario.Perfil);
        Assert.True(usuario.Id > 0);
    }

    [Fact]
    public async Task Login_com_senha_errada_retorna_401_json()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.PostAsJsonAsync(
            "/api/autenticacao/login", new { nome = "Dono", senha = "errada" });

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Contains("erro", await LerCorpoAsync(resposta));
    }

    [Fact]
    public async Task Rota_protegida_sem_cookie_retorna_401_json_sem_redirect()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/api/pecas");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Contains("erro", await LerCorpoAsync(resposta));
        Assert.True(resposta.Headers.Location is null,
            "401 não deve redirecionar para tela de login.");
    }

    [Fact]
    public async Task Rota_saude_e_anonima_sem_cookie()
    {
        var cliente = _fabrica.CreateClient();

        var resposta = await cliente.GetAsync("/api/saude");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    // --- Autorização por perfil (relatórios = Dono) ---

    [Fact]
    public async Task Relatorios_com_sessao_de_atendente_retorna_403()
    {
        var cliente = await LogarAsync("Atendente", "1234");

        var resposta = await cliente.GetAsync("/api/relatorios/faturamento");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("erro", await LerCorpoAsync(resposta));
    }

    [Fact]
    public async Task Relatorios_com_sessao_de_dono_retorna_200()
    {
        var cliente = await LogarAsync("Dono", "1234");

        var resposta = await cliente.GetAsync("/api/relatorios/faturamento");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    // --- Troca de senha ---

    [Fact]
    public async Task Troca_de_senha_com_atual_errada_retorna_403_e_mantem_sessao()
    {
        var cliente = await LogarAsync("Dono", "1234");

        var resposta = await cliente.PutAsJsonAsync(
            "/api/autenticacao/senha",
            new { senhaAtual = "errada", novaSenha = "5678" });

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Contains("erro", await LerCorpoAsync(resposta));

        // Sessão continua válida (usuário não é deslogado)
        var usuario = await cliente.GetFromJsonAsync<RespostaUsuario>(
            "/api/autenticacao/usuario-atual");
        Assert.Equal("Dono", usuario!.Nome);
    }

    [Fact]
    public async Task Troca_de_senha_com_nova_invalida_retorna_400()
    {
        var cliente = await LogarAsync("Dono", "1234");

        var respostaCurta = await cliente.PutAsJsonAsync(
            "/api/autenticacao/senha",
            new { senhaAtual = "1234", novaSenha = "12" });
        Assert.Equal(HttpStatusCode.BadRequest, respostaCurta.StatusCode);

        var respostaIgual = await cliente.PutAsJsonAsync(
            "/api/autenticacao/senha",
            new { senhaAtual = "1234", novaSenha = "1234" });
        Assert.Equal(HttpStatusCode.BadRequest, respostaIgual.StatusCode);
    }

    [Fact]
    public async Task Troca_de_senha_valida_mantem_sessao_e_logout_a_encerra()
    {
        var cliente = await LogarAsync("Dono", "1234");

        var troca = await cliente.PutAsJsonAsync(
            "/api/autenticacao/senha",
            new { senhaAtual = "1234", novaSenha = "5678" });
        Assert.Equal(HttpStatusCode.OK, troca.StatusCode);

        // Sessão permanece válida após a troca de senha
        var usuario = await cliente.GetFromJsonAsync<RespostaUsuario>(
            "/api/autenticacao/usuario-atual");
        Assert.Equal("Dono", usuario!.Nome);

        // Login com a nova senha funciona e a antiga não vale mais
        var clienteNovo = _fabrica.CreateClient();
        var loginAntigo = await clienteNovo.PostAsJsonAsync(
            "/api/autenticacao/login", new { nome = "Dono", senha = "1234" });
        Assert.Equal(HttpStatusCode.Unauthorized, loginAntigo.StatusCode);
        var loginNovo = await clienteNovo.PostAsJsonAsync(
            "/api/autenticacao/login", new { nome = "Dono", senha = "5678" });
        Assert.Equal(HttpStatusCode.OK, loginNovo.StatusCode);

        // Logout encerra a sessão
        var logout = await cliente.PostAsync("/api/autenticacao/logout", null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        var depoisDoLogout = await cliente.GetAsync("/api/autenticacao/usuario-atual");
        Assert.Equal(HttpStatusCode.Unauthorized, depoisDoLogout.StatusCode);
    }
}

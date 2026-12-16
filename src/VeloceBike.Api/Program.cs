using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Middleware;
using VeloceBike.Api.Servicos;

var construtor = WebApplication.CreateBuilder(args);

// Banco de dados SQLite local (arquivo veloce_bike.db na pasta do projeto).
// A chave "BancoSqlite" permite aos testes de integração apontarem para
// um banco temporário, sem migrar/semear o arquivo real da aplicação.
var caminhoBanco = construtor.Configuration["BancoSqlite"]
    ?? Path.Combine(AppContext.BaseDirectory, "veloce_bike.db");
construtor.Services.AddDbContext<AppDbContext>(opcoes =>
    opcoes.UseSqlite($"Data Source={caminhoBanco}"));

// Serviços de regras de negócio
construtor.Services.AddScoped<PecaService>();
construtor.Services.AddScoped<ClienteService>();
construtor.Services.AddScoped<BicicletaService>();
construtor.Services.AddScoped<EstoqueService>();
construtor.Services.AddScoped<FinanceiroService>();
construtor.Services.AddScoped<OrdemServicoService>();
construtor.Services.AddScoped<RelatorioService>();
construtor.Services.AddScoped<AlertaService>();
construtor.Services.AddScoped<AutenticacaoService>();

// Controllers (rotas definidas em arquivos individuais em Controllers/)
// Respostas JSON: enums como texto (ex.: "EmExecucao") e ciclos de navegação ignorados
construtor.Services.AddControllers().AddJsonOptions(opcoes =>
{
    opcoes.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    opcoes.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Autenticação por cookie de sessão (Etapa 6) — sem provedor externo na V1.
// Sem LoginPath/AccessDeniedPath: o desafio responde JSON direto (401/403),
// sem redirecionar para página de login.
construtor.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opcoes =>
    {
        opcoes.Cookie.Name = "VeloceBikeSessao";
        opcoes.Cookie.HttpOnly = true;
        opcoes.Cookie.SameSite = SameSiteMode.Lax;
        opcoes.ExpireTimeSpan = TimeSpan.FromHours(12);
        opcoes.SlidingExpiration = true;

        opcoes.Events.OnRedirectToLogin = contexto =>
            ResponderErroJson(contexto.Response,
                StatusCodes.Status401Unauthorized, "Não autenticado. Faça login.");
        opcoes.Events.OnRedirectToAccessDenied = contexto =>
            ResponderErroJson(contexto.Response,
                StatusCodes.Status403Forbidden, "Perfil sem permissão para esta ação.");
    });

// Política global: toda rota da API exige sessão autenticada, exceto as
// marcadas com [AllowAnonymous] (login e saúde).
construtor.Services.AddAuthorization(opcoes =>
{
    opcoes.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var app = construtor.Build();

// Garante a estrutura do banco via migrations e semeia os 5 usuários iniciais
using (var escopo = app.Services.CreateScope())
{
    var contexto = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
    contexto.Database.Migrate();
    BancoSeed.SemearUsuarios(contexto);
}

// Arquivos estáticos (frontend HTML/CSS/JS da pasta wwwroot)
// UseDefaultFiles deve vir ANTES de UseStaticFiles para servir o index.html na raiz
app.UseDefaultFiles();
app.UseStaticFiles();

// Tratamento centralizado das exceções personalizadas da aplicação
app.UseMiddleware<MiddlewareTratamentoErros>();

// Sessão (cookie) antes da autorização — política global RequireAuthenticatedUser
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Ouvindo na rede local (http://0.0.0.0:5000) — acessível também via http://localhost:5000
app.Urls.Add("http://0.0.0.0:5000");

app.Run();

// Resposta JSON de 401/403 do desafio de cookie (sem redirecionamento)
static async Task ResponderErroJson(HttpResponse resposta, int status, string mensagem)
{
    if (resposta.HasStarted)
    {
        return;
    }

    resposta.StatusCode = status;
    resposta.ContentType = "application/json; charset=utf-8";
    await resposta.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new { erro = mensagem }));
}

// Exposto para testes de integração (WebApplicationFactory)
public partial class Program { }

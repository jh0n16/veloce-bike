using System.Text.Encodings.Web;
using System.Text.Json;
using VeloceBike.Api.Excecoes;

namespace VeloceBike.Api.Middleware;

/// <summary>
/// Trata as exceções personalizadas da aplicação e converte em resposta HTTP padronizada.
/// Exceções desconhecidas são propagadas (tratadas pelo handler padrão do ASP.NET Core).
/// </summary>
public class MiddlewareTratamentoErros
{
    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        // Mantém acentos legíveis (ex.: "peça") em vez de \u00E7 na resposta
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly RequestDelegate _proximo;

    public MiddlewareTratamentoErros(RequestDelegate proximo)
    {
        _proximo = proximo;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        try
        {
            await _proximo(contexto);
        }
        catch (ExcecaoCredenciaisInvalidas ex)
        {
            await Responder(contexto, StatusCodes.Status401Unauthorized, ex.Message);
        }
        catch (ExcecaoRegistroNaoEncontrado ex)
        {
            await Responder(contexto, StatusCodes.Status404NotFound, ex.Message);
        }
        catch (ExcecaoNaoAutorizado ex)
        {
            await Responder(contexto, StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (ExcecaoRegraDeNegocio ex)
        {
            await Responder(contexto, StatusCodes.Status400BadRequest, ex.Message);
        }
    }

    private static async Task Responder(HttpContext contexto, int status, string mensagem)
    {
        if (contexto.Response.HasStarted)
        {
            return;
        }

        contexto.Response.StatusCode = status;
        contexto.Response.ContentType = "application/json; charset=utf-8";
        var corpo = JsonSerializer.Serialize(new { erro = mensagem }, OpcoesJson);
        await contexto.Response.WriteAsync(corpo);
    }
}

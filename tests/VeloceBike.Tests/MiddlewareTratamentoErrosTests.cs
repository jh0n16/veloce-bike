using System.Text;
using Microsoft.AspNetCore.Http;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Middleware;

namespace VeloceBike.Tests;

public class MiddlewareTratamentoErrosTests
{
    private static (HttpContext Contexto, MemoryStream Resposta) CriarContexto()
    {
        var contexto = new DefaultHttpContext();
        var resposta = new MemoryStream();
        contexto.Response.Body = resposta;
        return (contexto, resposta);
    }

    private static async Task<(int Status, string Corpo)> ExecutarMiddleware(Exception excecao)
    {
        var (contexto, resposta) = CriarContexto();
        var middleware = new MiddlewareTratamentoErros(_ => Task.FromException(excecao));

        await middleware.InvokeAsync(contexto);

        resposta.Position = 0;
        var corpo = await new StreamReader(resposta, Encoding.UTF8).ReadToEndAsync();
        return (contexto.Response.StatusCode, corpo);
    }

    [Fact]
    public async Task Regra_de_negocio_vira_400_com_mensagem()
    {
        var (status, corpo) = await ExecutarMiddleware(new ExcecaoRegraDeNegocio("Nome da peça é obrigatório."));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Contains("Nome da peça é obrigatório.", corpo);
        Assert.Contains("erro", corpo);
    }

    [Fact]
    public async Task Nao_autorizado_vira_403_com_mensagem()
    {
        var (status, corpo) = await ExecutarMiddleware(new ExcecaoNaoAutorizado("Apenas o Dono pode alterar preços."));

        Assert.Equal(StatusCodes.Status403Forbidden, status);
        Assert.Contains("Apenas o Dono pode alterar preços.", corpo);
    }

    [Fact]
    public async Task Registro_nao_encontrado_vira_404_com_mensagem()
    {
        var (status, corpo) = await ExecutarMiddleware(new ExcecaoRegistroNaoEncontrado("Peça não encontrada."));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        Assert.Contains("Peça não encontrada.", corpo);
    }

    [Fact]
    public async Task Excecoes_desconhecadas_nao_sao_engolidas_pelo_middleware()
    {
        var excecao = new Exception("erro inesperado");

        await Assert.ThrowsAsync<Exception>(() =>
            ExecutarMiddleware(excecao));
    }
}

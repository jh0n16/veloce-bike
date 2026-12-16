using System.Globalization;
using VeloceBike.Api.Dtos;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Conversores utilitários da aplicação (funções puras de conversão):
/// texto da query string em data/perfil, requisição de item em entidade
/// e período em limites de data/hora inclusivos dos relatórios.
/// </summary>
public static class Conversores
{
    /// <summary>
    /// Converte a requisição de item da OS (<see cref="ItemOSRequest"/>)
    /// na entidade <see cref="ItemOS"/> validando o tipo (Peca/Servico).
    /// O responsável pelo item vem da sessão no servidor (Etapa 6).
    /// </summary>
    public static ItemOS ConverterItemOS(ItemOSRequest request, int usuarioId)
    {
        if (!Enum.TryParse<TipoItemOS>(request.Tipo, ignoreCase: true, out var tipo) ||
            !Enum.IsDefined(tipo))
        {
            throw new ExcecaoRegraDeNegocio("Tipo de item inválido (Peca ou Servico).");
        }

        return new ItemOS
        {
            Tipo = tipo,
            Descricao = request.Descricao ?? string.Empty,
            Quantidade = request.Quantidade,
            ValorUnitario = request.ValorUnitario,
            PecaId = request.PecaId,
            UsuarioId = usuarioId
        };
    }

    /// <summary>
    /// Converte texto vindo da query string em <see cref="DateOnly"/>:
    /// aceita formato AAAA-MM-DD (invariante) e dd/MM/yyyy (pt-BR).
    /// </summary>
    public static DateOnly? ConverterData(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (DateOnly.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ||
            DateOnly.TryParse(valor, new CultureInfo("pt-BR"), DateTimeStyles.None, out data))
        {
            return data;
        }

        throw new ExcecaoRegraDeNegocio(
            $"Data inválida: '{valor}'. Use o formato AAAA-MM-DD.");
    }

    /// <summary>
    /// Converte um período (<see cref="DateOnly"/>) nos limites de data/hora
    /// inclusivos usados nas consultas dos relatórios.
    /// </summary>
    public static (DateTime Inicio, DateTime Fim) ConverterParaDatas(DateOnly inicio, DateOnly fim)
        => (inicio.ToDateTime(TimeOnly.MinValue), fim.ToDateTime(TimeOnly.MaxValue));
}

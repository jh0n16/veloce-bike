using System.Globalization;
using VeloceBike.Api.Excecoes;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Converte texto vindo da query string em <see cref="DateOnly"/>:
/// aceita formato AAAA-MM-DD (invariante) e dd/MM/yyyy (pt-BR).
/// </summary>
public static class ConversorData
{
    public static DateOnly? Converter(string? valor)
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
}

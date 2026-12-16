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
    /// </summary>
    public static ItemOS ConverterItemOS(ItemOSRequest request, int? usuarioPadrao)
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
            UsuarioId = request.UsuarioId ?? usuarioPadrao ?? 0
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
    /// Converte o texto do perfil vindo da query string em <see cref="Perfil"/>
    /// (Dono, Atendente ou Mecanico), exigindo-o como obrigatório.
    /// </summary>
    public static Perfil ConverterPerfil(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw new ExcecaoRegraDeNegocio(
                "O perfil do usuário é obrigatório (Dono, Atendente ou Mecanico).");
        }

        if (!Enum.TryParse<Perfil>(valor, ignoreCase: true, out var perfil) ||
            !Enum.IsDefined(perfil))
        {
            throw new ExcecaoRegraDeNegocio("Perfil de usuário inválido.");
        }

        return perfil;
    }

    /// <summary>
    /// Converte um período (<see cref="DateOnly"/>) nos limites de data/hora
    /// inclusivos usados nas consultas dos relatórios.
    /// </summary>
    public static (DateTime Inicio, DateTime Fim) ConverterParaDatas(DateOnly inicio, DateOnly fim)
        => (inicio.ToDateTime(TimeOnly.MinValue), fim.ToDateTime(TimeOnly.MaxValue));
}

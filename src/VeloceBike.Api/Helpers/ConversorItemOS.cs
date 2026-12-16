using VeloceBike.Api.Dtos;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Converte a requisição de item da OS (<see cref="ItemOSRequest"/>)
/// na entidade <see cref="ItemOS"/> validando o tipo (Peca/Servico).
/// </summary>
public static class ConversorItemOS
{
    public static ItemOS Converter(ItemOSRequest request, int? usuarioPadrao)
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
}

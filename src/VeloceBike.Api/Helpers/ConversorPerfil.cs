using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Converte o texto do perfil vindo da query string em <see cref="Perfil"/>
/// (Dono, Atendente ou Mecanico), exigindo-o como obrigatório.
/// </summary>
public static class ConversorPerfil
{
    public static Perfil Converter(string? valor)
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
}

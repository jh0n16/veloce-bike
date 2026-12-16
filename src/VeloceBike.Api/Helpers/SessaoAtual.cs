using System.Security.Claims;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Lê o usuário autenticado (cookie de sessão) nas claims — Etapa 6.
/// Os services continuam recebendo UsuarioId/Perfil por parâmetro;
/// quem os extrai é o controller, a partir da sessão no servidor.
/// </summary>
public static class SessaoAtual
{
    /// <summary>Nome da claim que guarda o perfil do usuário logado.</summary>
    public const string ClaimPerfil = "perfil";

    /// <summary>
    /// Identificador do usuário logado; sessão sem claim válida → 403.
    /// </summary>
    public static int ObterUsuarioId(this ClaimsPrincipal usuario)
    {
        var valor = usuario.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(valor, out var id) && id > 0)
        {
            return id;
        }

        throw new ExcecaoNaoAutorizado("Sessão inválida. Faça login novamente.");
    }

    /// <summary>
    /// Perfil do usuário logado (Dono, Atendente ou Mecanico); sessão
    /// sem claim válida → 403.
    /// </summary>
    public static Perfil ObterPerfil(this ClaimsPrincipal usuario)
    {
        var valor = usuario.FindFirstValue(ClaimPerfil);
        if (Enum.TryParse<Perfil>(valor, ignoreCase: true, out var perfil) &&
            Enum.IsDefined(perfil))
        {
            return perfil;
        }

        throw new ExcecaoNaoAutorizado("Sessão inválida. Faça login novamente.");
    }
}

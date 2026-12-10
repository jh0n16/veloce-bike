namespace VeloceBike.Api.Excecoes;

/// <summary>
/// O perfil do usuário não tem permissão para a ação (HTTP 403).
/// </summary>
public class ExcecaoNaoAutorizado : ExcecaoVeloceBike
{
    public ExcecaoNaoAutorizado(string mensagem) : base(mensagem)
    {
    }
}

namespace VeloceBike.Api.Excecoes;

/// <summary>
/// Usuário ou senha inválidos no login (Etapa 6) — respondida pelo
/// MiddlewareTratamentoErros como HTTP 401.
/// </summary>
public class ExcecaoCredenciaisInvalidas : ExcecaoVeloceBike
{
    public ExcecaoCredenciaisInvalidas(string mensagem) : base(mensagem)
    {
    }
}

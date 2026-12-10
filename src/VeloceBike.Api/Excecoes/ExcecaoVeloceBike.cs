namespace VeloceBike.Api.Excecoes;

/// <summary>
/// Base de todas as exceções de negócio da aplicação.
/// </summary>
public abstract class ExcecaoVeloceBike : Exception
{
    protected ExcecaoVeloceBike(string mensagem) : base(mensagem)
    {
    }
}

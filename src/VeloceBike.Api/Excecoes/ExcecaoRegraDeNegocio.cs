namespace VeloceBike.Api.Excecoes;

/// <summary>
/// Violação de regra de negócio ou dado inválido (HTTP 400).
/// </summary>
public class ExcecaoRegraDeNegocio : ExcecaoVeloceBike
{
    public ExcecaoRegraDeNegocio(string mensagem) : base(mensagem)
    {
    }
}

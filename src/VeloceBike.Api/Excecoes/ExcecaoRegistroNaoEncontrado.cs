namespace VeloceBike.Api.Excecoes;

/// <summary>
/// Registro solicitado não existe no banco (HTTP 404).
/// </summary>
public class ExcecaoRegistroNaoEncontrado : ExcecaoVeloceBike
{
    public ExcecaoRegistroNaoEncontrado(string mensagem) : base(mensagem)
    {
    }
}

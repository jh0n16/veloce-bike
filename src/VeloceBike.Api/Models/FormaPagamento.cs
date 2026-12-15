namespace VeloceBike.Api.Models;

/// <summary>
/// Formas de pagamento aceitas pela oficina (SPEC, seção 4).
/// </summary>
public enum FormaPagamento
{
    Pix,
    Dinheiro,
    CartaoDebito,
    CartaoCredito
}

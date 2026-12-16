namespace VeloceBike.Api.Dtos;

/// <summary>Total faturado em uma forma de pagamento no período.</summary>
public record TotalPorFormaPagamento(string Forma, decimal Total);

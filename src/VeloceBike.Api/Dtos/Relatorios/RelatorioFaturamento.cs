namespace VeloceBike.Api.Dtos;

/// <summary>
/// Bloco 1 do SPEC: faturamento bruto separado entre mão de obra e peças
/// (sem rateio de desconto) e soma dos descontos concedidos no período.
/// Regime de encerramento: o período filtra pela data de encerramento da OS.
/// </summary>
public record RelatorioFaturamento(
    DateOnly De,
    DateOnly Ate,
    decimal MaoObra,
    decimal Pecas,
    decimal TotalDescontos,
    List<TotalPorFormaPagamento> PorFormaPagamento);

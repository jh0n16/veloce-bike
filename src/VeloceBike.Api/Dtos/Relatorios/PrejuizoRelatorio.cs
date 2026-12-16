namespace VeloceBike.Api.Dtos;

/// <summary>Custo de uma baixa por Perda/Defeito no período.</summary>
public record PrejuizoRelatorio(
    int MovimentacaoId,
    string Peca,
    int Quantidade,
    string Motivo,
    decimal CustoUnitario,
    decimal CustoTotal,
    DateTime DataHora,
    int? NumeroOS,
    string Responsavel);

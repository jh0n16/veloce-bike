namespace VeloceBike.Api.Dtos;

/// <summary>Bloco 2 do SPEC: prejuízos com peças defeituosas e garantias.</summary>
public record RelatorioPrejuizosGarantias(
    DateOnly De,
    DateOnly Ate,
    decimal CustoTotalPrejuizos,
    List<PrejuizoRelatorio> Prejuizos,
    int QuantidadeGarantias,
    List<GarantiaRelatorio> Garantias);

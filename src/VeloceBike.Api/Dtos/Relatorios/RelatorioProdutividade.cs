namespace VeloceBike.Api.Dtos;

/// <summary>
/// Bloco 3 do SPEC: produtividade por mecânico e dinheiro parado
/// (orçamentos aguardando aprovação + bikes prontas há 7 dias ou mais).
/// Os valores parados são snapshot atual, sem filtro de período.
/// </summary>
public record RelatorioProdutividade(
    DateOnly De,
    DateOnly Ate,
    List<ProdutividadeMecanico> OsEncerradasPorMecanico,
    decimal ValorOrcamentosAguardando,
    decimal ValorBikesProntasParadas);

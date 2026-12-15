namespace VeloceBike.Api.Models;

// DTOs de resposta dos relatórios gerenciais e alertas (Etapa 5).
// Regime de encerramento: o período filtra pela data de encerramento da OS.

/// <summary>Total faturado em uma forma de pagamento no período.</summary>
public record TotalPorFormaPagamento(string Forma, decimal Total);

/// <summary>
/// Bloco 1 do SPEC: faturamento bruto separado entre mão de obra e peças
/// (sem rateio de desconto) e soma dos descontos concedidos no período.
/// </summary>
public record RelatorioFaturamento(
    DateOnly De,
    DateOnly Ate,
    decimal MaoObra,
    decimal Pecas,
    decimal TotalDescontos,
    List<TotalPorFormaPagamento> PorFormaPagamento);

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

/// <summary>OS aberta como Retorno em Garantia no período.</summary>
public record GarantiaRelatorio(
    int NumeroOS,
    DateTime DataHoraEntrada,
    StatusOS Status,
    string Cliente);

/// <summary>Bloco 2 do SPEC: prejuízos com peças defeituosas e garantias.</summary>
public record RelatorioPrejuizosGarantias(
    DateOnly De,
    DateOnly Ate,
    decimal CustoTotalPrejuizos,
    List<PrejuizoRelatorio> Prejuizos,
    int QuantidadeGarantias,
    List<GarantiaRelatorio> Garantias);

/// <summary>Quantidade de OS encerradas por mecânico no período.</summary>
public record ProdutividadeMecanico(int UsuarioId, string Nome, int OsEncerradas);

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

/// <summary>OS com bike pronta para retirada há 7 dias ou mais (alerta).</summary>
public record BicicletaParada(
    int OrdemServicoId,
    int NumeroOS,
    string Cliente,
    string TelefoneWhatsApp,
    string Bicicleta,
    int DiasParada,
    decimal ValorTotal);

/// <summary>Agregado da tela inicial: alertas de estoque crítico e bike parada.</summary>
public record Alertas(
    List<Peca> ItensParaComprar,
    List<BicicletaParada> BicicletasParadas);

using VeloceBike.Api.Models;

namespace VeloceBike.Api.Dtos;

/// <summary>Agregado da tela inicial: alertas de estoque crítico e bike parada.</summary>
public record Alertas(
    List<Peca> ItensParaComprar,
    List<BicicletaParada> BicicletasParadas);

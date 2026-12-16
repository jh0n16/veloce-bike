using VeloceBike.Api.Models;

namespace VeloceBike.Api.Dtos;

/// <summary>OS aberta como Retorno em Garantia no período.</summary>
public record GarantiaRelatorio(
    int NumeroOS,
    DateTime DataHoraEntrada,
    StatusOS Status,
    string Cliente);

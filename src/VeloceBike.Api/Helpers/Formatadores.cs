using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Formatadores de texto legível usados em mensagens de erro e
/// notificações (funções puras de formatação).
/// </summary>
public static class Formatadores
{
    /// <summary>
    /// Formata o <see cref="StatusOS"/> em texto legível
    /// (ex.: "Aguardando Avaliação").
    /// </summary>
    public static string FormatarStatus(StatusOS status) => status switch
    {
        StatusOS.AguardandoAvaliacao => "Aguardando Avaliação",
        StatusOS.AguardandoAprovacao => "Aguardando Aprovação do Cliente",
        StatusOS.PausadaImprevisto => "Pausada (Imprevisto)",
        StatusOS.EmExecucao => "Em Execução",
        StatusOS.ProntaParaRetirada => "Pronta para Retirada",
        StatusOS.Encerrada => "Encerrada",
        StatusOS.Cancelada => "Cancelada",
        _ => status.ToString()
    };
}

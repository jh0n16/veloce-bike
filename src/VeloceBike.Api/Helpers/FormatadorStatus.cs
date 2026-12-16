using VeloceBike.Api.Models;

namespace VeloceBike.Api.Helpers;

/// <summary>
/// Formata o <see cref="StatusOS"/> em texto legível para mensagens
/// de erro e notificações (ex.: "Aguardando Avaliação").
/// </summary>
public static class FormatadorStatus
{
    public static string Formatar(StatusOS status) => status switch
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

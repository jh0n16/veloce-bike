namespace VeloceBike.Api.Models;

/// <summary>
/// Tipo da movimentação de estoque (Etapa 4):
/// Reserva em OS, Baixa definitiva no encerramento, Devolução no
/// cancelamento e Perda/Defeito com motivo.
/// </summary>
public enum TipoMovimentacao
{
    Reserva,
    Baixa,
    Devolucao,
    Perda
}

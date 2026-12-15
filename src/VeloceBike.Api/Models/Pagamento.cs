namespace VeloceBike.Api.Models;

/// <summary>
/// Registro de um pagamento recebido contra uma OS
/// (Etapa 3 — apenas registra; encerramento/baixa ficam na Etapa 4).
/// </summary>
public class Pagamento
{
    public int Id { get; set; }

    public int OrdemServicoId { get; set; }

    public FormaPagamento Forma { get; set; }

    /// <summary>Valor efetivamente pago nesta parcela/movimento.</summary>
    public decimal ValorPago { get; set; }

    public DateTime DataHora { get; set; }

    /// <summary>
    /// Sinal de encomenda de 50% (Etapa 4): marca o recebimento como sinal
    /// de peça fora de estoque. Entra na soma dos pagamentos do fechamento
    /// e é abatido automaticamente do valor total.
    /// </summary>
    public bool EhSinal { get; set; }

    /// <summary>Usuário que registrou o recebimento.</summary>
    public int UsuarioId { get; set; }

    public OrdemServico? OrdemServico { get; set; }
    public Usuario? Usuario { get; set; }
}

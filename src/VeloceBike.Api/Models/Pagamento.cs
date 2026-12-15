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

    /// <summary>Usuário que registrou o recebimento.</summary>
    public int UsuarioId { get; set; }

    public OrdemServico? OrdemServico { get; set; }
    public Usuario? Usuario { get; set; }
}

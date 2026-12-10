namespace VeloceBike.Api.Models;

public class Peca
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Marca { get; set; } = string.Empty;
    public decimal PrecoCusto { get; set; }
    public decimal PrecoVenda { get; set; }
    public int QuantidadeTotal { get; set; }
    public int QuantidadeReservada { get; set; }
    public int EstoqueMinimo { get; set; }

    /// <summary>
    /// Saldo disponível para novos serviços = total físico menos reservas.
    /// </summary>
    public int SaldoDisponivel => QuantidadeTotal - QuantidadeReservada;
}

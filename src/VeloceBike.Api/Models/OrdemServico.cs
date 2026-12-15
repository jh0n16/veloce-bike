namespace VeloceBike.Api.Models;

/// <summary>
/// Ordem de Serviço: número sequencial por ano, dados do cliente/bike,
/// previsão de entrega (data + turno), relato e financeiro.
/// </summary>
public class OrdemServico
{
    public int Id { get; set; }

    /// <summary>Número sequencial da OS (reinicia a cada ano).</summary>
    public int NumeroOS { get; set; }

    /// <summary>Ano de referência da numeração sequencial.</summary>
    public int Ano { get; set; }

    public DateTime DataHoraEntrada { get; set; }
    public TipoOS Tipo { get; set; }
    public StatusOS Status { get; set; }

    public int ClienteId { get; set; }
    public int BicicletaId { get; set; }

    public DateOnly? PrevisaoEntrega { get; set; }
    public Turno? Turno { get; set; }

    public string RelatoCliente { get; set; } = string.Empty;
    public string Acessorios { get; set; } = string.Empty;

    /// <summary>Valor total da OS (zerado para Retorno em Garantia).</summary>
    public decimal ValorTotal { get; set; }

    /// <summary>
    /// Desconto aplicado em percentual (0–100), sempre em Pix ou Dinheiro.
    /// Recalcula o ValorTotal a partir da soma dos itens (Etapa 3).
    /// </summary>
    public decimal Desconto { get; set; }

    /// <summary>Usuário responsável pela abertura da OS.</summary>
    public int UsuarioId { get; set; }

    /// <summary>Data/hora da última mudança de status.</summary>
    public DateTime DataHoraStatus { get; set; }

    /// <summary>OS anterior vinculada (obrigatória para Retorno em Garantia).</summary>
    public int? OrdemServicoOriginalId { get; set; }

    /// <summary>Data/hora em que a OS foi encerrada (base do cálculo de garantia de 90 dias).</summary>
    public DateTime? DataHoraEncerramento { get; set; }

    public Cliente? Cliente { get; set; }
    public Bicicleta? Bicicleta { get; set; }
    public Usuario? Usuario { get; set; }
    public OrdemServico? OrdemServicoOriginal { get; set; }

    public List<ItemOS> Itens { get; set; } = [];
    public List<AtribuicaoMecanico> Atribuicoes { get; set; } = [];
    public List<Pagamento> Pagamentos { get; set; } = [];
}

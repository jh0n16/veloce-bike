namespace VeloceBike.Api.Models;

/// <summary>
/// Movimentação de estoque auditável (Etapa 4): toda alteração de saldo
/// de uma peça gera um registro com tipo, quantidade, responsável e,
/// quando houver, a OS de origem. Perda/Defeito exige motivo.
/// </summary>
public class MovimentacaoEstoque
{
    public int Id { get; set; }

    public int PecaId { get; set; }

    public TipoMovimentacao Tipo { get; set; }

    public int Quantidade { get; set; }

    /// <summary>Motivo obrigatório em Perda/Defeito; vazio nos demais tipos.</summary>
    public string Motivo { get; set; } = string.Empty;

    /// <summary>Usuário que executou a movimentação.</summary>
    public int UsuarioId { get; set; }

    public DateTime DataHora { get; set; }

    /// <summary>OS de origem da movimentação (quando aplicável).</summary>
    public int? OrdemServicoId { get; set; }

    public Peca? Peca { get; set; }
    public Usuario? Usuario { get; set; }
    public OrdemServico? OrdemServico { get; set; }
}

namespace VeloceBike.Api.Models;

/// <summary>
/// Item de uma OS: peça (com vínculo opcional ao estoque) ou serviço/mão de obra.
/// </summary>
public class ItemOS
{
    public int Id { get; set; }
    public int OrdemServicoId { get; set; }
    public TipoItemOS Tipo { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public int Quantidade { get; set; }
    public decimal ValorUnitario { get; set; }

    /// <summary>Peça do estoque vinculada ao item (quando for item do tipo Peca).</summary>
    public int? PecaId { get; set; }

    /// <summary>Usuário que registrou o item.</summary>
    public int UsuarioId { get; set; }

    public OrdemServico? OrdemServico { get; set; }
    public Peca? Peca { get; set; }
    public Usuario? Usuario { get; set; }
}

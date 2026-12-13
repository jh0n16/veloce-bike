namespace VeloceBike.Api.Models;

/// <summary>
/// Vincula um mecânico a uma OS. A atribuição mais recente é a vigente.
/// </summary>
public class AtribuicaoMecanico
{
    public int Id { get; set; }
    public int OrdemServicoId { get; set; }
    public int UsuarioId { get; set; }
    public DateTime DataAtribuicao { get; set; }

    public OrdemServico? OrdemServico { get; set; }
    public Usuario? Usuario { get; set; }
}

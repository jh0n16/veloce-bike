namespace VeloceBike.Api.Models;

public class Bicicleta
{
    public int Id { get; set; }
    public string Marca { get; set; } = string.Empty;
    public string Modelo { get; set; } = string.Empty;
    public string Cor { get; set; } = string.Empty;
    public DateTime DataEntrada { get; set; }
}

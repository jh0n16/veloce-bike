namespace VeloceBike.Api.Models;

public enum Perfil
{
    Dono,
    Atendente,
    Mecanico
}

public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Senha { get; set; } = string.Empty;
    public Perfil Perfil { get; set; }
    public bool Ativo { get; set; } = true;
}

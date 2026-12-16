namespace VeloceBike.Api.Dtos;

// Requisição de alteração de preços de uma peça (Etapa 1): só o Dono
public record PrecosRequest(decimal PrecoCusto, decimal PrecoVenda, string UsuarioPerfil);

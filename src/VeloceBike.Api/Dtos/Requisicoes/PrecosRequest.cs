namespace VeloceBike.Api.Dtos;

// Requisição de alteração de preços de uma peça (Etapa 1): só o Dono.
// O perfil vem da sessão no servidor (Etapa 6), nunca do corpo.
public record PrecosRequest(decimal PrecoCusto, decimal PrecoVenda);

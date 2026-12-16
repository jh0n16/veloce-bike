namespace VeloceBike.Api.Dtos;

// Requisição do sinal de encomenda de 50% (Etapa 4).
// O usuário vem da sessão no servidor (Etapa 6), nunca do corpo.
public record SinalRequest(int PecaId, string FormaPagamento);

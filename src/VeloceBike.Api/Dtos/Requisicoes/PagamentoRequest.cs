namespace VeloceBike.Api.Dtos;

// Requisição de registro de pagamento (Etapa 3).
// O usuário vem da sessão no servidor (Etapa 6), nunca do corpo.
public record PagamentoRequest(string FormaPagamento, decimal ValorPago);

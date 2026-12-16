namespace VeloceBike.Api.Dtos;

// Requisição de registro de pagamento (Etapa 3)
public record PagamentoRequest(string FormaPagamento, decimal ValorPago, int UsuarioId);

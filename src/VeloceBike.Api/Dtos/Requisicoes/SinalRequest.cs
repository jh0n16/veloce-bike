namespace VeloceBike.Api.Dtos;

// Requisição do sinal de encomenda de 50% (Etapa 4)
public record SinalRequest(int PecaId, string FormaPagamento, int UsuarioId);

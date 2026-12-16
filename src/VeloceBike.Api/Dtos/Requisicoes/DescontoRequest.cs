namespace VeloceBike.Api.Dtos;

// Requisição da trava de desconto (Etapa 3): forma de pagamento no
// corpo; o perfil vem da sessão no servidor (Etapa 6), nunca do corpo.
public record DescontoRequest(decimal Percentual, string FormaPagamento);

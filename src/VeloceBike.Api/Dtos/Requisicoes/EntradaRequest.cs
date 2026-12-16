namespace VeloceBike.Api.Dtos;

// Requisição de entrada de mercadoria de uma peça (Etapa 1).
// O perfil vem da sessão no servidor (Etapa 6), nunca do corpo.
public record EntradaRequest(int Quantidade, decimal? NovoPrecoCusto = null, decimal? NovoPrecoVenda = null);

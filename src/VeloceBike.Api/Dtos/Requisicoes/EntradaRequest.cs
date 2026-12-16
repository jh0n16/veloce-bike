namespace VeloceBike.Api.Dtos;

// Requisição de entrada de mercadoria de uma peça (Etapa 1)
public record EntradaRequest(int Quantidade, string UsuarioPerfil, decimal? NovoPrecoCusto = null, decimal? NovoPrecoVenda = null);

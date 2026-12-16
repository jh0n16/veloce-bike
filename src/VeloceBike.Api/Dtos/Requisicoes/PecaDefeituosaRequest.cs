namespace VeloceBike.Api.Dtos;

// Requisição de baixa por Perda/Defeito de peça avariada (Etapa 4).
// O usuário vem da sessão no servidor (Etapa 6), nunca do corpo.
public record PecaDefeituosaRequest(int PecaId, int Quantidade, string? Motivo);

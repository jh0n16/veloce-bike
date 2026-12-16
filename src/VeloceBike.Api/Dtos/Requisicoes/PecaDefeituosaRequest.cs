namespace VeloceBike.Api.Dtos;

// Requisição de baixa por Perda/Defeito de peça avariada (Etapa 4)
public record PecaDefeituosaRequest(int PecaId, int Quantidade, string? Motivo, int UsuarioId);

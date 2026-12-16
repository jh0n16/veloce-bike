namespace VeloceBike.Api.Dtos;

// Requisição de item da OS (peça ou serviço).
// O responsável (UsuarioId) vem da sessão no servidor (Etapa 6).
public record ItemOSRequest(
    string Tipo,
    string Descricao,
    int Quantidade,
    decimal ValorUnitario,
    int? PecaId = null);

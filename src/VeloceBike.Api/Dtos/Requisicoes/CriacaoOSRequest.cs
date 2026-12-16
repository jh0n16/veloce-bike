namespace VeloceBike.Api.Dtos;

// Requisição de criação de OS (3 tipos) das rotas de ordens de serviço.
// O responsável (UsuarioId) vem da sessão no servidor (Etapa 6).
public record CriacaoOSRequest(
    string Tipo,
    int ClienteId,
    int BicicletaId,
    DateOnly? PrevisaoEntrega,
    string? Turno,
    string RelatoCliente,
    string? Acessorios,
    List<ItemOSRequest>? Itens,
    int? OrdemServicoOriginalId = null);

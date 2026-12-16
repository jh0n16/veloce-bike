namespace VeloceBike.Api.Dtos;

// Requisição de criação de OS (3 tipos) das rotas de ordens de serviço
public record CriacaoOSRequest(
    string Tipo,
    int ClienteId,
    int BicicletaId,
    int UsuarioId,
    DateOnly? PrevisaoEntrega,
    string? Turno,
    string RelatoCliente,
    string? Acessorios,
    List<ItemOSRequest>? Itens,
    int? OrdemServicoOriginalId = null);

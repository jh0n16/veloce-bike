namespace VeloceBike.Api.Dtos;

// Requisição de item da OS (peça ou serviço)
public record ItemOSRequest(
    string Tipo,
    string Descricao,
    int Quantidade,
    decimal ValorUnitario,
    int? PecaId = null,
    int? UsuarioId = null);

namespace VeloceBike.Api.Dtos;

/// <summary>OS com bike pronta para retirada há 7 dias ou mais (alerta).</summary>
public record BicicletaParada(
    int OrdemServicoId,
    int NumeroOS,
    string Cliente,
    string TelefoneWhatsApp,
    string Bicicleta,
    int DiasParada,
    decimal ValorTotal);

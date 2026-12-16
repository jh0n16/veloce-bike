using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Dtos;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Alertas da tela inicial (Etapa 5): "Itens para Comprar" (estoque
/// crítico, reaproveitado da Etapa 1) e "Bicicleta Parada" — OS em
/// Pronta para Retirada há 7 dias ou mais. Visível a todos os perfis.
/// </summary>
public class AlertaService
{
    private readonly AppDbContext _contexto;
    private readonly PecaService _pecaService;

    public AlertaService(AppDbContext contexto, PecaService pecaService)
    {
        _contexto = contexto;
        _pecaService = pecaService;
    }

    public async Task<Alertas> ObterAlertasAsync()
    {
        var itensParaComprar = await _pecaService.ObterItensParaComprarAsync();

        // "Há 7 dias ou mais": data da mudança para ProntaParaRetirada
        // até o limite de 7 dias corridos atrás (inclusive).
        var limiteSeteDias = DateTime.Today.AddDays(-7);
        var paradas = await _contexto.OrdensServico
            .AsNoTracking()
            .Include(o => o.Cliente)
            .Include(o => o.Bicicleta)
            .Where(o => o.Status == StatusOS.ProntaParaRetirada &&
                        o.DataHoraStatus.Date <= limiteSeteDias)
            .OrderBy(o => o.DataHoraStatus)
            .ToListAsync();

        var bicicletasParadas = paradas
            .Select(o => new BicicletaParada(
                o.Id,
                o.NumeroOS,
                o.Cliente?.NomeCompleto ?? string.Empty,
                o.Cliente?.TelefoneWhatsApp ?? string.Empty,
                $"{o.Bicicleta?.Marca} {o.Bicicleta?.Modelo}".Trim(),
                (int)(DateTime.Today.Date - o.DataHoraStatus.Date).TotalDays,
                o.ValorTotal))
            .ToList();

        return new Alertas(itensParaComprar, bicicletasParadas);
    }
}

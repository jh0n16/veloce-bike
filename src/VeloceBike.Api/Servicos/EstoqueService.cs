using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Reserva de peças do estoque (Etapa 3): quem reservou fica com a peça
/// (sem preempção). Estorno/baixa definitiva ficam na Etapa 4.
/// </summary>
public class EstoqueService
{
    private readonly AppDbContext _contexto;

    public EstoqueService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    /// <summary>
    /// Reserva <paramref name="quantidade"/> unidades da peça, subtraindo do
    /// saldo disponível. Lança <see cref="ExcecaoRegraDeNegocio"/> quando o
    /// saldo é insuficiente (conflito pela última unidade).
    /// A persistência é feita pelo chamador (mesma transação da OS).
    /// </summary>
    public async Task ReservarAsync(int pecaId, int quantidade)
    {
        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade reservada deve ser maior que zero.");
        }

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        if (peca.QuantidadeTotal - peca.QuantidadeReservada < quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                $"Peça '{peca.Nome}' esgotou: saldo disponível insuficiente. " +
                "A peça precisa ser encomendada antes de confirmar o prazo.");
        }

        peca.QuantidadeReservada += quantidade;
        // Sem SaveChanges: o chamador persiste junto com a OS (atomicidade).
    }
}

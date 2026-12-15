using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Estoque da oficina (Etapa 3 e 4): reserva sem preempção (quem reservou
/// fica com a peça), estorno no cancelamento, baixa definitiva no
/// encerramento e baixa separada por Perda/Defeito. Toda movimentação
/// gera um registro auditável em <see cref="MovimentacaoEstoque"/>.
/// A persistência é feita pelo chamador (mesma transação da OS).
/// </summary>
public class EstoqueService
{
    private readonly AppDbContext _contexto;

    public EstoqueService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    /// <summary>
    /// Valida sem alterar nada que a peça tenha saldo disponível suficiente
    /// (usado na passagem de validação antes de reservar em lote).
    /// </summary>
    public async Task ValidarDisponibilidadeAsync(int pecaId, int quantidade)
    {
        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade reservada deve ser maior que zero.");
        }

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        if (peca.SaldoDisponivel < quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                $"Peça '{peca.Nome}' esgotou: saldo disponível insuficiente. " +
                "A peça precisa ser encomendada antes de confirmar o prazo.");
        }
    }

    /// <summary>
    /// Reserva <paramref name="quantidade"/> unidades da peça, subtraindo do
    /// saldo disponível, e registra o movimento de Reserva vinculado à OS.
    /// Lança <see cref="ExcecaoRegraDeNegocio"/> quando o saldo é insuficiente
    /// (conflito pela última unidade, sem preempção).
    /// </summary>
    public async Task<MovimentacaoEstoque> ReservarAsync(int pecaId, int quantidade, OrdemServico ordem)
    {
        await ValidarDisponibilidadeAsync(pecaId, quantidade);

        var peca = await _contexto.Pecas.FirstAsync(p => p.Id == pecaId);
        peca.QuantidadeReservada += quantidade;

        return RegistrarMovimento(pecaId, TipoMovimentacao.Reserva, quantidade,
            string.Empty, ordem.UsuarioId, ordem);
    }

    /// <summary>
    /// Devolve <paramref name="quantidade"/> unidades ao saldo disponível
    /// (estorno da reserva) e registra o movimento de Devolução.
    /// </summary>
    public async Task<MovimentacaoEstoque> EstornarAsync(int pecaId, int quantidade, OrdemServico ordem)
    {
        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade estornada deve ser maior que zero.");
        }

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        if (peca.QuantidadeReservada < quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                $"Saldo reservado insuficiente da peça '{peca.Nome}' para estorno.");
        }

        peca.QuantidadeReservada -= quantidade;

        return RegistrarMovimento(pecaId, TipoMovimentacao.Devolucao, quantidade,
            string.Empty, ordem.UsuarioId, ordem);
    }

    /// <summary>
    /// Baixa definitiva: sai do estoque físico e das reservas ao mesmo tempo
    /// (executada no encerramento da OS paga).
    /// </summary>
    public async Task<MovimentacaoEstoque> BaixarAsync(int pecaId, int quantidade, OrdemServico ordem)
    {
        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade baixada deve ser maior que zero.");
        }

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        if (peca.QuantidadeTotal < quantidade || peca.QuantidadeReservada < quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                $"Saldo insuficiente da peça '{peca.Nome}' para a baixa definitiva.");
        }

        peca.QuantidadeTotal -= quantidade;
        peca.QuantidadeReservada -= quantidade;

        return RegistrarMovimento(pecaId, TipoMovimentacao.Baixa, quantidade,
            string.Empty, ordem.UsuarioId, ordem);
    }

    /// <summary>
    /// Baixa por Perda/Defeito (Etapa 4): desconta a unidade avariada do
    /// estoque físico como prejuízo, com motivo obrigatório. Não mexe nas
    /// reservas — o chamador decide a substituta para a OS.
    /// </summary>
    public async Task<MovimentacaoEstoque> RegistrarPerdaAsync(int pecaId, int quantidade,
        string motivo, int usuarioId, OrdemServico ordem)
    {
        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade perdida deve ser maior que zero.");
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ExcecaoRegraDeNegocio(
                "O motivo da baixa por Perda/Defeito é obrigatório.");
        }

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        if (peca.QuantidadeTotal < quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                $"Saldo físico insuficiente da peça '{peca.Nome}' para registrar a perda.");
        }

        peca.QuantidadeTotal -= quantidade;

        return RegistrarMovimento(pecaId, TipoMovimentacao.Perda, quantidade,
            motivo, usuarioId, ordem);
    }

    // --- Auxiliar ---

    private MovimentacaoEstoque RegistrarMovimento(int pecaId, TipoMovimentacao tipo,
        int quantidade, string motivo, int usuarioId, OrdemServico ordem)
    {
        var movimento = new MovimentacaoEstoque
        {
            PecaId = pecaId,
            Tipo = tipo,
            Quantidade = quantidade,
            Motivo = motivo,
            UsuarioId = usuarioId,
            DataHora = DateTime.Now,
            OrdemServico = ordem
        };

        // A FK é corrigida pelo EF no SaveChanges junto com a OS (atomicidade)
        _contexto.MovimentacoesEstoque.Add(movimento);
        return movimento;
    }
}

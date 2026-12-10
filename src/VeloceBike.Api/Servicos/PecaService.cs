using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

public class PecaService
{
    private readonly AppDbContext _contexto;

    public PecaService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    public async Task<Peca> CadastrarAsync(Peca peca)
    {
        if (string.IsNullOrWhiteSpace(peca.Nome))
        {
            throw new ExcecaoRegraDeNegocio("O nome da peça é obrigatório.");
        }

        if (peca.QuantidadeTotal < 0 || peca.QuantidadeReservada < 0 || peca.EstoqueMinimo < 0)
        {
            throw new ExcecaoRegraDeNegocio("Quantidades e estoque mínimo não podem ser negativos.");
        }

        if (peca.QuantidadeReservada > peca.QuantidadeTotal)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade reservada não pode ser maior que a quantidade total.");
        }

        if (peca.PrecoCusto < 0 || peca.PrecoVenda < 0)
        {
            throw new ExcecaoRegraDeNegocio("Preços não podem ser negativos.");
        }

        _contexto.Pecas.Add(peca);
        await _contexto.SaveChangesAsync();
        return peca;
    }

    /// <summary>
    /// Alteração de preços base: permitida apenas ao perfil Dono (regra do SPEC).
    /// </summary>
    public async Task AlterarPrecosAsync(int pecaId, decimal precoCusto, decimal precoVenda, Perfil usuarioPerfil)
    {
        if (usuarioPerfil != Perfil.Dono)
        {
            throw new ExcecaoNaoAutorizado("Apenas o Dono pode alterar preços base de peças.");
        }

        if (precoCusto < 0 || precoVenda < 0)
        {
            throw new ExcecaoRegraDeNegocio("Preços não podem ser negativos.");
        }

        var peca = await _contexto.Pecas.FindAsync(pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        peca.PrecoCusto = precoCusto;
        peca.PrecoVenda = precoVenda;
        await _contexto.SaveChangesAsync();
    }

    /// <summary>
    /// Entrada de mercadoria via nota fiscal: soma ao estoque físico e
    /// permite atualizar preços de custo e venda (feita pelo Dono).
    /// </summary>
    public async Task RegistrarEntradaAsync(int pecaId, int quantidade, Perfil usuarioPerfil,
        decimal? novoPrecoCusto = null, decimal? novoPrecoVenda = null)
    {
        if (usuarioPerfil != Perfil.Dono)
        {
            throw new ExcecaoNaoAutorizado("Entrada de mercadoria permitida apenas ao Dono.");
        }

        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade da entrada deve ser maior que zero.");
        }

        var peca = await _contexto.Pecas.FindAsync(pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        peca.QuantidadeTotal += quantidade;

        if (novoPrecoCusto.HasValue)
        {
            if (novoPrecoCusto.Value < 0)
            {
                throw new ExcecaoRegraDeNegocio("Preço de custo não pode ser negativo.");
            }
            peca.PrecoCusto = novoPrecoCusto.Value;
        }

        if (novoPrecoVenda.HasValue)
        {
            if (novoPrecoVenda.Value < 0)
            {
                throw new ExcecaoRegraDeNegocio("Preço de venda não pode ser negativo.");
            }
            peca.PrecoVenda = novoPrecoVenda.Value;
        }

        await _contexto.SaveChangesAsync();
    }

    /// <summary>
    /// Alerta "Itens para Comprar": saldo disponível ≤ estoque mínimo.
    /// </summary>
    public async Task<List<Peca>> ObterItensParaComprarAsync()
    {
        return await _contexto.Pecas
            .Where(p => p.QuantidadeTotal - p.QuantidadeReservada <= p.EstoqueMinimo)
            .OrderBy(p => p.Nome)
            .ToListAsync();
    }

    public async Task<List<Peca>> ObterTodasAsync()
    {
        return await _contexto.Pecas.OrderBy(p => p.Nome).ToListAsync();
    }

    public async Task<Peca?> ObterPorIdAsync(int pecaId)
    {
        return await _contexto.Pecas.FindAsync(pecaId);
    }
}

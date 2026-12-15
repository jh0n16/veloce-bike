using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Regras financeiras da OS (Etapa 3): trava de desconto e
/// registro de pagamentos. Encerramento/baixa ficam na Etapa 4.
/// </summary>
public class FinanceiroService
{
    private readonly AppDbContext _contexto;

    public FinanceiroService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    /// <summary>
    /// Aplica (ou edita) o desconto percentual da OS.
    /// Regras do SPEC: desconto só em Pix ou Dinheiro (nenhuma forma de
    /// cartão aceita desconto, nem mesmo pelo Dono); Atendente até 10%;
    /// acima de 10% exige Dono. Recalcula o ValorTotal sempre a partir da
    /// soma dos itens (nunca sobre o valor já descontado).
    /// </summary>
    public async Task<OrdemServico> AplicarDescontoAsync(int ordemServicoId,
        decimal percentual, FormaPagamento forma, Perfil usuarioPerfil)
    {
        if (!Enum.IsDefined(forma))
        {
            throw new ExcecaoRegraDeNegocio("Forma de pagamento inválida.");
        }

        var ordem = await _contexto.OrdensServico
            .Include(o => o.Itens)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (ordem.Status is StatusOS.Encerrada or StatusOS.Cancelada)
        {
            throw new ExcecaoRegraDeNegocio(
                "Não é possível aplicar desconto em OS encerrada ou cancelada.");
        }

        if (percentual < 0 || percentual > 100)
        {
            throw new ExcecaoRegraDeNegocio(
                "O percentual de desconto deve estar entre 0 e 100.");
        }

        if (forma is FormaPagamento.CartaoDebito or FormaPagamento.CartaoCredito)
        {
            throw new ExcecaoRegraDeNegocio(
                "Desconto permitido apenas para pagamento em Pix ou Dinheiro.");
        }

        if (percentual > 10 && usuarioPerfil != Perfil.Dono)
        {
            throw new ExcecaoNaoAutorizado(
                "Descontos acima de 10% exigem aprovação do Dono.");
        }

        ordem.Desconto = percentual;
        ordem.ValorTotal = CalcularValorTotalComDesconto(ordem);
        await _contexto.SaveChangesAsync();
        return ordem;
    }

    /// <summary>
    /// Registra um recebimento contra a OS. Apenas registra: confirmar o
    /// pagamento total e encerrar a OS é regra da Etapa 4.
    /// </summary>
    public async Task<Pagamento> RegistrarPagamentoAsync(int ordemServicoId,
        FormaPagamento forma, decimal valorPago, int usuarioId)
    {
        if (!Enum.IsDefined(forma))
        {
            throw new ExcecaoRegraDeNegocio(
                "Forma de pagamento inválida (Pix, Dinheiro, CartaoDebito ou CartaoCredito).");
        }

        if (valorPago <= 0)
        {
            throw new ExcecaoRegraDeNegocio("O valor pago deve ser maior que zero.");
        }

        if (!await _contexto.OrdensServico.AnyAsync(o => o.Id == ordemServicoId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");
        }

        if (!await _contexto.Usuarios.AnyAsync(u => u.Id == usuarioId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");
        }

        var pagamento = new Pagamento
        {
            OrdemServicoId = ordemServicoId,
            Forma = forma,
            ValorPago = valorPago,
            DataHora = DateTime.Now,
            UsuarioId = usuarioId
        };

        _contexto.Pagamentos.Add(pagamento);
        await _contexto.SaveChangesAsync();
        return pagamento;
    }

    /// <summary>
    /// Soma dos itens menos o desconto percentual.
    /// Retorno em Garantia tem valor zerado (SPEC), mesmo com itens.
    /// </summary>
    private static decimal CalcularValorTotalComDesconto(OrdemServico ordem)
    {
        var baseValor = ordem.Tipo == TipoOS.RetornoGarantia
            ? 0m
            : ordem.Itens.Sum(i => i.Quantidade * i.ValorUnitario);

        var total = baseValor * (1 - ordem.Desconto / 100);
        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }
}

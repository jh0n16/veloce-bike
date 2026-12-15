using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Regras financeiras da OS (Etapa 3 e 4): trava de desconto,
/// registro de pagamentos, sinal de encomenda de 50% e quitação
/// exigida no encerramento.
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
    /// Registra o recebimento do sinal de encomenda de 50% (SPEC, seção 4):
    /// aplicável apenas a OS Para Orçamento com peça fora de estoque
    /// (saldo insuficiente para os itens). O sinal é um Pagamento marcado
    /// com <see cref="Pagamento.EhSinal"/>: já entra na soma dos pagamentos
    /// e é abatido automaticamente no fechamento. Um único sinal por OS.
    /// </summary>
    public async Task<Pagamento> RegistrarSinalAsync(int ordemServicoId, int pecaId,
        FormaPagamento forma, int usuarioId)
    {
        if (!Enum.IsDefined(forma))
        {
            throw new ExcecaoRegraDeNegocio(
                "Forma de pagamento inválida (Pix, Dinheiro, CartaoDebito ou CartaoCredito).");
        }

        var ordem = await _contexto.OrdensServico
            .Include(o => o.Itens)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (ordem.Status is StatusOS.Encerrada or StatusOS.Cancelada)
        {
            throw new ExcecaoRegraDeNegocio(
                "Não é possível registrar sinal em OS encerrada ou cancelada.");
        }

        if (ordem.Tipo != TipoOS.ParaOrcamento)
        {
            throw new ExcecaoRegraDeNegocio(
                "Sinal de encomenda aplicável apenas a OS Para Orçamento.");
        }

        var item = ordem.Itens.FirstOrDefault(i => i.PecaId == pecaId)
            ?? throw new ExcecaoRegraDeNegocio(
                "A peça informada não integra os itens desta OS.");

        var peca = await _contexto.Pecas.FirstOrDefaultAsync(p => p.Id == pecaId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");

        // Só há encomenda (e sinal) se a peça não pode ser atendida pelo saldo
        if (item.Reservada || peca.SaldoDisponivel >= item.Quantidade)
        {
            throw new ExcecaoRegraDeNegocio(
                "A peça já está disponível em estoque: não há encomenda pendente que justifique o sinal.");
        }

        if (await _contexto.Pagamentos.AnyAsync(p => p.OrdemServicoId == ordem.Id && p.EhSinal))
        {
            throw new ExcecaoRegraDeNegocio("Já existe um sinal registrado para esta OS.");
        }

        if (!await _contexto.Usuarios.AnyAsync(u => u.Id == usuarioId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");
        }

        // 50% do preço de venda da peça encomendada × quantidade do item
        var valorSinal = Math.Round(
            peca.PrecoVenda * item.Quantidade * 0.5m, 2, MidpointRounding.AwayFromZero);

        var pagamento = new Pagamento
        {
            OrdemServicoId = ordem.Id,
            Forma = forma,
            ValorPago = valorSinal,
            DataHora = DateTime.Now,
            UsuarioId = usuarioId,
            EhSinal = true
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

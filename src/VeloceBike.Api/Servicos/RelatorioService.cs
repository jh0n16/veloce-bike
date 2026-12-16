using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Dtos;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Relatórios gerenciais da Etapa 5 (SPEC, seção 5): faturamento e
/// descontos, prejuízos e garantias, produtividade e dinheiro parado.
/// Período em regime de encerramento (filtrado por DataHoraEncerramento)
/// e acesso exclusivo do perfil Dono.
/// </summary>
public class RelatorioService
{
    private readonly AppDbContext _contexto;

    public RelatorioService(AppDbContext contexto)
    {
        _contexto = contexto;
    }

    /// <summary>
    /// Bloco 1 — Faturamento e Descontos: mão de obra e peças em bruto
    /// (sem rateio), soma dos descontos e total por forma de pagamento
    /// das OS encerradas no período. Retorno em Garantia é excluído
    /// (valor zerado, nunca cobrado). Vendas avulsas fora do escopo da V1.
    /// </summary>
    public async Task<RelatorioFaturamento> ObterFaturamentoAsync(
        DateOnly? de, DateOnly? ate, Perfil usuarioPerfil)
    {
        ValidarPerfilDono(usuarioPerfil);
        var (inicio, fim) = ResolverPeriodo(de, ate);
        var (inicioDt, fimDt) = ConverterParaDatas(inicio, fim);

        var encerradas = await _contexto.OrdensServico
            .AsNoTracking()
            .Include(o => o.Itens)
            .Include(o => o.Pagamentos)
            .Where(o => o.Status == StatusOS.Encerrada &&
                        o.DataHoraEncerramento != null &&
                        o.DataHoraEncerramento >= inicioDt &&
                        o.DataHoraEncerramento <= fimDt &&
                        o.Tipo != TipoOS.RetornoGarantia)
            .ToListAsync();

        var maoObra = encerradas.Sum(o => o.Itens
            .Where(i => i.Tipo == TipoItemOS.Servico)
            .Sum(i => i.Quantidade * i.ValorUnitario));

        var pecas = encerradas.Sum(o => o.Itens
            .Where(i => i.Tipo == TipoItemOS.Peca)
            .Sum(i => i.Quantidade * i.ValorUnitario));

        // Desconto concedido = bruto dos itens menos o valor total cobrado
        var totalDescontos = encerradas.Sum(o =>
            o.Itens.Sum(i => i.Quantidade * i.ValorUnitario) - o.ValorTotal);

        var porForma = encerradas
            .SelectMany(o => o.Pagamentos)
            .GroupBy(p => p.Forma)
            .Select(g => new TotalPorFormaPagamento(g.Key.ToString(), g.Sum(p => p.ValorPago)))
            .OrderBy(p => p.Forma)
            .ToList();

        return new RelatorioFaturamento(inicio, fim, maoObra, pecas, totalDescontos, porForma);
    }

    /// <summary>
    /// Bloco 2 — Prejuízos e Garantias: custo das baixas por Perda/Defeito
    /// no período (pelo preço de custo atual da peça — não há histórico de
    /// custo) e contagem das OS abertas como Retorno em Garantia no período
    /// (independente do status atual).
    /// </summary>
    public async Task<RelatorioPrejuizosGarantias> ObterPrejuizosGarantiasAsync(
        DateOnly? de, DateOnly? ate, Perfil usuarioPerfil)
    {
        ValidarPerfilDono(usuarioPerfil);
        var (inicio, fim) = ResolverPeriodo(de, ate);
        var (inicioDt, fimDt) = ConverterParaDatas(inicio, fim);

        var perdas = await _contexto.MovimentacoesEstoque
            .AsNoTracking()
            .Include(m => m.Peca)
            .Include(m => m.OrdemServico)
            .Include(m => m.Usuario)
            .Where(m => m.Tipo == TipoMovimentacao.Perda &&
                        m.DataHora >= inicioDt &&
                        m.DataHora <= fimDt)
            .OrderByDescending(m => m.DataHora)
            .ToListAsync();

        var prejuizos = perdas.Select(m =>
        {
            var custoUnitario = m.Peca?.PrecoCusto ?? 0m;
            return new PrejuizoRelatorio(
                m.Id,
                m.Peca?.Nome ?? string.Empty,
                m.Quantidade,
                m.Motivo,
                custoUnitario,
                Math.Round(custoUnitario * m.Quantidade, 2, MidpointRounding.AwayFromZero),
                m.DataHora,
                m.OrdemServico?.NumeroOS,
                m.Usuario?.Nome ?? string.Empty);
        }).ToList();

        var garantias = await _contexto.OrdensServico
            .AsNoTracking()
            .Include(o => o.Cliente)
            .Where(o => o.Tipo == TipoOS.RetornoGarantia &&
                        o.DataHoraEntrada >= inicioDt &&
                        o.DataHoraEntrada <= fimDt)
            .OrderBy(o => o.DataHoraEntrada)
            .ToListAsync();

        var listaGarantias = garantias
            .Select(o => new GarantiaRelatorio(
                o.NumeroOS,
                o.DataHoraEntrada,
                o.Status,
                o.Cliente?.NomeCompleto ?? string.Empty))
            .ToList();

        return new RelatorioPrejuizosGarantias(
            inicio,
            fim,
            prejuizos.Sum(p => p.CustoTotal),
            prejuizos,
            listaGarantias.Count,
            listaGarantias);
    }

    /// <summary>
    /// Bloco 3 — Produtividade e Dinheiro Parado: OS encerradas por
    /// mecânico no período (um mecânico por OS — a mais recente), valor
    /// preso em orçamentos aguardando aprovação e valor preso em bikes
    /// prontas para retirada há 7 dias ou mais (snapshot atual).
    /// </summary>
    public async Task<RelatorioProdutividade> ObterProdutividadeAsync(
        DateOnly? de, DateOnly? ate, Perfil usuarioPerfil)
    {
        ValidarPerfilDono(usuarioPerfil);
        var (inicio, fim) = ResolverPeriodo(de, ate);
        var (inicioDt, fimDt) = ConverterParaDatas(inicio, fim);

        var encerradas = await _contexto.OrdensServico
            .AsNoTracking()
            .Include(o => o.Atribuicoes)
            .Where(o => o.Status == StatusOS.Encerrada &&
                        o.DataHoraEncerramento != null &&
                        o.DataHoraEncerramento >= inicioDt &&
                        o.DataHoraEncerramento <= fimDt)
            .ToListAsync();

        // Um mecânico por OS: fica com a atribuição mais recente
        // (normaliza também dados legados com múltiplas atribuições).
        var contagem = encerradas
            .Select(o => o.Atribuicoes
                .OrderByDescending(a => a.DataAtribuicao)
                .ThenByDescending(a => a.Id)
                .FirstOrDefault()?.UsuarioId)
            .Where(usuarioId => usuarioId.HasValue)
            .Select(usuarioId => usuarioId!.Value)
            .GroupBy(usuarioId => usuarioId)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Count());

        var mecanicos = await _contexto.Usuarios
            .AsNoTracking()
            .Where(u => u.Perfil == Perfil.Mecanico && u.Ativo)
            .ToListAsync();

        var porMecanico = mecanicos
            .Select(u => new ProdutividadeMecanico(
                u.Id, u.Nome, contagem.GetValueOrDefault(u.Id)))
            .OrderByDescending(m => m.OsEncerradas)
            .ThenBy(m => m.Nome)
            .ToList();

        var valorOrcamentos = await _contexto.OrdensServico
            .AsNoTracking()
            .Where(o => o.Status == StatusOS.AguardandoAprovacao)
            .SumAsync(o => (decimal?)o.ValorTotal) ?? 0m;

        // "Há 7 dias ou mais": data da mudança para ProntaParaRetirada
        // até o limite de 7 dias corridos atrás (inclusive).
        var limiteSeteDias = DateTime.Today.AddDays(-7);
        var valorBikesParadas = await _contexto.OrdensServico
            .AsNoTracking()
            .Where(o => o.Status == StatusOS.ProntaParaRetirada &&
                        o.DataHoraStatus.Date <= limiteSeteDias)
            .SumAsync(o => (decimal?)o.ValorTotal) ?? 0m;

        return new RelatorioProdutividade(
            inicio, fim, porMecanico, valorOrcamentos, valorBikesParadas);
    }

    // --- Regras auxiliares ---

    /// <summary>Relatórios gerenciais são exclusivos do Dono (SPEC, seção 1).</summary>
    private static void ValidarPerfilDono(Perfil usuarioPerfil)
    {
        if (usuarioPerfil != Perfil.Dono)
        {
            throw new ExcecaoNaoAutorizado(
                "Relatórios gerenciais disponíveis apenas para o perfil Dono.");
        }
    }

    /// <summary>
    /// Período inclusivo: sem datas usa o mês corrente; sem data inicial
    /// usa o começo do mês da data final; sem data final usa hoje.
    /// </summary>
    private static (DateOnly Inicio, DateOnly Fim) ResolverPeriodo(DateOnly? de, DateOnly? ate)
    {
        DateOnly inicio;
        DateOnly fim;

        if (de is null && ate is null)
        {
            var hoje = DateOnly.FromDateTime(DateTime.Today);
            inicio = new DateOnly(hoje.Year, hoje.Month, 1);
            fim = new DateOnly(hoje.Year, hoje.Month, DateTime.DaysInMonth(hoje.Year, hoje.Month));
        }
        else if (de is null)
        {
            var referencia = ate!.Value;
            inicio = new DateOnly(referencia.Year, referencia.Month, 1);
            fim = referencia;
        }
        else
        {
            inicio = de.Value;
            fim = ate ?? DateOnly.FromDateTime(DateTime.Today);
        }

        if (inicio > fim)
        {
            throw new ExcecaoRegraDeNegocio(
                "Período inválido: a data inicial não pode ser posterior à data final.");
        }

        return (inicio, fim);
    }

    /// <summary>Converte o período (DateOnly) em limites de data/hora inclusivos.</summary>
    private static (DateTime Inicio, DateTime Fim) ConverterParaDatas(DateOnly inicio, DateOnly fim)
        => (inicio.ToDateTime(TimeOnly.MinValue), fim.ToDateTime(TimeOnly.MaxValue));
}

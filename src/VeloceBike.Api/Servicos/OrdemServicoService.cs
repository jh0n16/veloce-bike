using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Regras de negócio da Ordem de Serviço (Etapa 2):
/// criação dos 3 tipos, fluxo de status, numeração sequencial por ano,
/// itens da OS e atribuição de mecânico.
/// </summary>
public class OrdemServicoService
{
    private readonly AppDbContext _contexto;
    private readonly EstoqueService _estoque;

    public OrdemServicoService(AppDbContext contexto, EstoqueService estoque)
    {
        _contexto = contexto;
        _estoque = estoque;
    }

    /// <summary>
    /// Transições de status permitidas por status atual.
    /// Encerrada e Cancelada são estados finais.
    /// </summary>
    private static readonly Dictionary<StatusOS, StatusOS[]> TransicoesPermitidas = new()
    {
        [StatusOS.AguardandoAvaliacao] = [StatusOS.EmExecucao, StatusOS.AguardandoAprovacao, StatusOS.Cancelada],
        [StatusOS.AguardandoAprovacao] = [StatusOS.EmExecucao, StatusOS.Cancelada],
        [StatusOS.EmExecucao] = [StatusOS.ProntaParaRetirada, StatusOS.PausadaImprevisto, StatusOS.Cancelada],
        [StatusOS.PausadaImprevisto] = [StatusOS.EmExecucao, StatusOS.Cancelada],
        // Pronta para Retirada só avança para Encerrada (não permite cancelamento nesse status).
        [StatusOS.ProntaParaRetirada] = [StatusOS.Encerrada],
        [StatusOS.Encerrada] = [],
        [StatusOS.Cancelada] = []
    };

    /// <summary>
    /// Cria uma OS: Serviço Direto (exige itens), Para Orçamento (entra sem valor fechado)
    /// ou Retorno em Garantia (vinculado a OS anterior encerrada há menos de 90 dias, valor zerado).
    /// </summary>
    public async Task<OrdemServico> CriarAsync(OrdemServico ordem, List<ItemOS>? itens = null)
    {
        if (string.IsNullOrWhiteSpace(ordem.RelatoCliente))
        {
            throw new ExcecaoRegraDeNegocio("O relato do cliente é obrigatório.");
        }

        if (!ordem.PrevisaoEntrega.HasValue)
        {
            throw new ExcecaoRegraDeNegocio("A previsão de entrega é obrigatória.");
        }

        if (!ordem.Turno.HasValue)
        {
            throw new ExcecaoRegraDeNegocio("O turno da previsão de entrega é obrigatório (Manhã ou Tarde).");
        }

        if (!await _contexto.Clientes.AnyAsync(c => c.Id == ordem.ClienteId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Cliente não encontrado.");
        }

        if (!await _contexto.Bicicletas.AnyAsync(b => b.Id == ordem.BicicletaId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Bicicleta não encontrada.");
        }

        if (!await _contexto.Usuarios.AnyAsync(u => u.Id == ordem.UsuarioId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Usuário responsável não encontrado.");
        }

        // Itens informados na criação (podem vir na lista da própria OS ou no parâmetro)
        var listaItens = new List<ItemOS>(ordem.Itens);
        if (itens is not null)
        {
            listaItens.AddRange(itens);
        }

        foreach (var item in listaItens)
        {
            await ValidarItemAsync(item);
            item.UsuarioId = ordem.UsuarioId;
        }

        if (ordem.Tipo == TipoOS.ServicoDireto && listaItens.Count == 0)
        {
            throw new ExcecaoRegraDeNegocio(
                "Serviço Direto exige ao menos um item (peça ou serviço) com preço fechado no balcão.");
        }

        if (ordem.Tipo == TipoOS.RetornoGarantia)
        {
            await ValidarVinculoGarantiaAsync(ordem.OrdemServicoOriginalId);
        }

        // Numeração sequencial por ano (reinicia a cada ano)
        var agora = DateTime.Now;
        ordem.DataHoraEntrada = agora;
        ordem.DataHoraStatus = agora;
        ordem.Ano = agora.Year;
        ordem.NumeroOS = (await _contexto.OrdensServico
            .Where(o => o.Ano == ordem.Ano)
            .MaxAsync(o => (int?)o.NumeroOS)) ?? 0;
        ordem.NumeroOS++;
        ordem.Status = StatusOS.AguardandoAvaliacao;
        ordem.ValorTotal = CalcularValorTotal(ordem.Tipo, listaItens);

        foreach (var item in listaItens)
        {
            if (!ordem.Itens.Contains(item))
            {
                ordem.Itens.Add(item);
            }
        }

        // Reserva de peças do Serviço Direto na abertura (Etapa 3):
        // sem preempção — se o saldo não bastar, a criação falha.
        if (ordem.Tipo == TipoOS.ServicoDireto)
        {
            foreach (var item in listaItens.Where(i => i.PecaId.HasValue))
            {
                await _estoque.ReservarAsync(item.PecaId!.Value, item.Quantidade);
            }
        }

        _contexto.OrdensServico.Add(ordem);
        await _contexto.SaveChangesAsync();
        return ordem;
    }

    /// <summary>
    /// Fila de prioridade dos mecânicos (Etapa 3):
    /// 1) Serviço Direto com previsão hoje ou atrasada, por hora de entrada
    ///    (SD com previsão futura não aparece até o dia);
    /// 2) Orçamentos aprovados, por previsão de entrega mais próxima;
    /// 3) Retorno em Garantia no fim, também por previsão.
    /// Somente OS em Execução entram na fila.
    /// </summary>
    public async Task<List<OrdemServico>> ObterFilaAsync()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        var emExecucao = await _contexto.OrdensServico
            .AsNoTracking()
            .Include(o => o.Itens)
            .Include(o => o.Cliente)
            .Include(o => o.Bicicleta)
            .Where(o => o.Status == StatusOS.EmExecucao)
            .ToListAsync();

        return emExecucao
            .Where(o => o.Tipo != TipoOS.ServicoDireto ||
                        (o.PrevisaoEntrega.HasValue && o.PrevisaoEntrega.Value <= hoje))
            .OrderBy(o => o.Tipo == TipoOS.ServicoDireto ? 0
                        : o.Tipo == TipoOS.ParaOrcamento ? 1
                        : 2)
            .ThenBy(o => o.Tipo == TipoOS.ServicoDireto
                ? o.DataHoraEntrada.Ticks
                : (o.PrevisaoEntrega ?? DateOnly.MaxValue).DayNumber)
            .ThenBy(o => o.NumeroOS)
            .ToList();
    }

    /// <summary>
    /// Aplica uma transição de status válida no fluxo da OS.
    /// </summary>
    public async Task<OrdemServico> AlterarStatusAsync(int ordemServicoId, StatusOS novoStatus)
    {
        var ordem = await _contexto.OrdensServico
            .Include(o => o.Itens)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (!TransicoesPermitidas[ordem.Status].Contains(novoStatus))
        {
            throw new ExcecaoRegraDeNegocio(
                $"Transição de status inválida: {FormatarStatus(ordem.Status)} → {FormatarStatus(novoStatus)}.");
        }

        // Regras específicas por tipo de OS na avaliação inicial
        if (ordem.Status == StatusOS.AguardandoAvaliacao)
        {
            if (novoStatus == StatusOS.AguardandoAprovacao && ordem.Tipo != TipoOS.ParaOrcamento)
            {
                throw new ExcecaoRegraDeNegocio(
                    "Apenas OS Para Orçamento aguardam aprovação do cliente.");
            }

            if (novoStatus == StatusOS.EmExecucao && ordem.Tipo == TipoOS.ParaOrcamento)
            {
                throw new ExcecaoRegraDeNegocio(
                    "OS Para Orçamento precisa ser aprovada pelo cliente antes de iniciar a execução.");
            }
        }

        // Aprovação do orçamento: reserva as peças dos itens (Etapa 3).
        // Sem preempção — se o saldo não bastar, a aprovação é bloqueada e
        // o status permanece o mesmo (persistência acontece só no final).
        if (ordem.Status == StatusOS.AguardandoAprovacao && novoStatus == StatusOS.EmExecucao)
        {
            foreach (var item in ordem.Itens.Where(i => i.PecaId.HasValue))
            {
                await _estoque.ReservarAsync(item.PecaId!.Value, item.Quantidade);
            }
        }

        ordem.Status = novoStatus;
        ordem.DataHoraStatus = DateTime.Now;

        if (novoStatus == StatusOS.Encerrada)
        {
            ordem.DataHoraEncerramento = DateTime.Now;
        }

        await _contexto.SaveChangesAsync();
        return ordem;
    }

    /// <summary>
    /// Adiciona um item (peça ou serviço) a uma OS e recalcula o valor total.
    /// Proibido em OS encerrada ou cancelada.
    /// </summary>
    public async Task<ItemOS> AdicionarItemAsync(int ordemServicoId, ItemOS item)
    {
        var ordem = await _contexto.OrdensServico
            .Include(o => o.Itens)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (ordem.Status is StatusOS.Encerrada or StatusOS.Cancelada)
        {
            throw new ExcecaoRegraDeNegocio(
                "Não é possível adicionar itens em OS encerrada ou cancelada.");
        }

        await ValidarItemAsync(item);

        if (!await _contexto.Usuarios.AnyAsync(u => u.Id == item.UsuarioId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Usuário responsável não encontrado.");
        }

        item.OrdemServicoId = ordem.Id;
        ordem.Itens.Add(item);
        // Recalcula a partir dos itens, mantendo o desconto já aplicado (Etapa 3)
        var baseValor = CalcularValorTotal(ordem.Tipo, ordem.Itens);
        ordem.ValorTotal = Math.Round(
            baseValor * (1 - ordem.Desconto / 100), 2, MidpointRounding.AwayFromZero);

        await _contexto.SaveChangesAsync();
        return item;
    }

    /// <summary>
    /// Atribui um mecânico (perfil Mecânico) a uma OS.
    /// </summary>
    public async Task<AtribuicaoMecanico> AtribuirMecanicoAsync(int ordemServicoId, int usuarioId)
    {
        if (!await _contexto.OrdensServico.AnyAsync(o => o.Id == ordemServicoId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");
        }

        var usuario = await _contexto.Usuarios.FindAsync(usuarioId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");

        if (usuario.Perfil != Perfil.Mecanico)
        {
            throw new ExcecaoRegraDeNegocio(
                "Apenas usuários com perfil Mecânico podem ser atribuídos a uma OS.");
        }

        var atribuicao = new AtribuicaoMecanico
        {
            OrdemServicoId = ordemServicoId,
            UsuarioId = usuarioId,
            DataAtribuicao = DateTime.Now
        };

        _contexto.AtribuicoesMecanico.Add(atribuicao);
        await _contexto.SaveChangesAsync();
        return atribuicao;
    }

    public async Task<List<OrdemServico>> ObterTodasAsync()
    {
        return await _contexto.OrdensServico
            .Include(o => o.Itens)
            .Include(o => o.Cliente)
            .Include(o => o.Bicicleta)
            .OrderByDescending(o => o.DataHoraEntrada)
            .ToListAsync();
    }

    public async Task<OrdemServico?> ObterPorIdAsync(int ordemServicoId)
    {
        return await _contexto.OrdensServico
            .AsSplitQuery()
            .Include(o => o.Itens)
            .Include(o => o.Cliente)
            .Include(o => o.Bicicleta)
            .Include(o => o.Atribuicoes)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId);
    }

    // --- Regras auxiliares ---

    private async Task ValidarVinculoGarantiaAsync(int? ordemServicoOriginalId)
    {
        if (!ordemServicoOriginalId.HasValue)
        {
            throw new ExcecaoRegraDeNegocio(
                "Retorno em Garantia exige vínculo com a OS anterior.");
        }

        var original = await _contexto.OrdensServico
            .FirstOrDefaultAsync(o => o.Id == ordemServicoOriginalId.Value)
            ?? throw new ExcecaoRegistroNaoEncontrado("OS original não encontrada.");

        if (original.Status != StatusOS.Encerrada || !original.DataHoraEncerramento.HasValue)
        {
            throw new ExcecaoRegraDeNegocio(
                "A OS original deve estar encerrada para gerar um Retorno em Garantia.");
        }

        if ((DateTime.Now - original.DataHoraEncerramento.Value).TotalDays >= 90)
        {
            throw new ExcecaoRegraDeNegocio(
                "Retorno em Garantia permitido apenas em OS encerrada há menos de 90 dias.");
        }
    }

    private async Task ValidarItemAsync(ItemOS item)
    {
        if (string.IsNullOrWhiteSpace(item.Descricao))
        {
            throw new ExcecaoRegraDeNegocio("A descrição do item é obrigatória.");
        }

        if (item.Quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade do item deve ser maior que zero.");
        }

        if (item.ValorUnitario < 0)
        {
            throw new ExcecaoRegraDeNegocio("O valor unitário do item não pode ser negativo.");
        }

        if (item.PecaId.HasValue &&
            !await _contexto.Pecas.AnyAsync(p => p.Id == item.PecaId.Value))
        {
            throw new ExcecaoRegistroNaoEncontrado("Peça não encontrada.");
        }
    }

    private static decimal CalcularValorTotal(TipoOS tipo, IEnumerable<ItemOS> itens)
    {
        // Retorno em Garantia tem valor zerado (SPEC), mesmo com itens registrados.
        if (tipo == TipoOS.RetornoGarantia)
        {
            return 0m;
        }

        return itens.Sum(i => i.Quantidade * i.ValorUnitario);
    }

    private static string FormatarStatus(StatusOS status) => status switch
    {
        StatusOS.AguardandoAvaliacao => "Aguardando Avaliação",
        StatusOS.AguardandoAprovacao => "Aguardando Aprovação do Cliente",
        StatusOS.PausadaImprevisto => "Pausada (Imprevisto)",
        StatusOS.EmExecucao => "Em Execução",
        StatusOS.ProntaParaRetirada => "Pronta para Retirada",
        StatusOS.Encerrada => "Encerrada",
        StatusOS.Cancelada => "Cancelada",
        _ => status.ToString()
    };
}

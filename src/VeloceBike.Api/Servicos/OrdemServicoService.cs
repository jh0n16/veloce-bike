using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Servicos;

/// <summary>
/// Regras de negócio da Ordem de Serviço (Etapa 2 e 4):
/// criação dos 3 tipos, fluxo de status, numeração sequencial por ano,
/// itens da OS, atribuição de mecânico, estorno no cancelamento,
/// baixa definitiva no encerramento e baixa por Perda/Defeito.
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

        var itensComPeca = listaItens.Where(i => i.PecaId.HasValue).ToList();

        // Reserva de peças do Serviço Direto na abertura (Etapa 3):
        // sem preempção — se o saldo não bastar, a criação falha.
        // Valida tudo antes de mutar o estoque: se algo faltar, nada é
        // alterado no contexto e a OS não fica órfã.
        if (ordem.Tipo == TipoOS.ServicoDireto)
        {
            foreach (var item in itensComPeca)
            {
                await _estoque.ValidarDisponibilidadeAsync(item.PecaId!.Value, item.Quantidade);
            }
        }

        _contexto.OrdensServico.Add(ordem);

        if (ordem.Tipo == TipoOS.ServicoDireto)
        {
            foreach (var item in itensComPeca)
            {
                await _estoque.ReservarAsync(item.PecaId!.Value, item.Quantidade, ordem);
                item.Reservada = true;
            }
        }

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

        // Fechamento só com a OS quitada (Etapa 4): a soma dos pagamentos,
        // incluindo o sinal de 50%, precisa cobrir o valor total.
        // Validado antes de qualquer mutação (status e estoque intactos se falhar).
        if (novoStatus == StatusOS.Encerrada)
        {
            var pagamentos = await _contexto.Pagamentos
                .Where(p => p.OrdemServicoId == ordem.Id)
                .ToListAsync();
            var totalPago = pagamentos.Sum(p => p.ValorPago);

            if (totalPago < ordem.ValorTotal)
            {
                throw new ExcecaoRegraDeNegocio(
                    $"Encerramento bloqueado: saldo em aberto de {ordem.ValorTotal - totalPago}. " +
                    "Confirme o pagamento total antes de encerrar a OS.");
            }
        }

        // Aprovação do orçamento: reserva as peças dos itens (Etapa 3).
        // Sem preempção — se o saldo não bastar, a aprovação é bloqueada e
        // o status permanece o mesmo (persistência acontece só no final).
        if (ordem.Status == StatusOS.AguardandoAprovacao && novoStatus == StatusOS.EmExecucao)
        {
            await ReservarPecasPendentesAsync(ordem);
        }

        // Retorno em Garantia entra em execução com reserva de peças (Etapa 4):
        // o estoque sai normalmente, mesmo com valor zerado para o cliente.
        if (ordem.Status == StatusOS.AguardandoAvaliacao &&
            novoStatus == StatusOS.EmExecucao &&
            ordem.Tipo == TipoOS.RetornoGarantia)
        {
            await ReservarPecasPendentesAsync(ordem);
        }

        // Cancelamento: estorno automático das peças reservadas (Etapa 4).
        // Itens nunca reservados (orçamento não aprovado) não são tocados.
        if (novoStatus == StatusOS.Cancelada)
        {
            foreach (var item in ordem.Itens.Where(i => i.PecaId.HasValue && i.Reservada))
            {
                await _estoque.EstornarAsync(item.PecaId!.Value, item.Quantidade, ordem);
                item.Reservada = false;
            }
        }

        ordem.Status = novoStatus;
        ordem.DataHoraStatus = DateTime.Now;

        if (novoStatus == StatusOS.Encerrada)
        {
            // Baixa definitiva das peças reservadas (Etapa 4):
            // sai do estoque físico e das reservas de uma vez.
            foreach (var item in ordem.Itens.Where(i => i.PecaId.HasValue && i.Reservada))
            {
                await _estoque.BaixarAsync(item.PecaId!.Value, item.Quantidade, ordem);
                item.Reservada = false;
            }

            ordem.DataHoraEncerramento = DateTime.Now;
        }

        await _contexto.SaveChangesAsync();
        return ordem;
    }

    /// <summary>
    /// Reserva em lote as peças dos itens ainda não reservados.
    /// Valida tudo antes de mutar o estoque (sem preempção): se alguma
    /// peça não tiver saldo, nada é alterado e a transição é bloqueada.
    /// </summary>
    private async Task ReservarPecasPendentesAsync(OrdemServico ordem)
    {
        var pendentes = ordem.Itens.Where(i => i.PecaId.HasValue && !i.Reservada).ToList();

        foreach (var item in pendentes)
        {
            await _estoque.ValidarDisponibilidadeAsync(item.PecaId!.Value, item.Quantidade);
        }

        foreach (var item in pendentes)
        {
            await _estoque.ReservarAsync(item.PecaId!.Value, item.Quantidade, ordem);
            item.Reservada = true;
        }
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

        // Reserva imediata quando a OS já compromete estoque (Etapa 4):
        // Serviço Direto (sempre) e OS já aprovada/em execução.
        // Orçamento antes da aprovação e Garantia antes da execução reservam
        // depois, nos respectivos fluxos de status — evita reserva em dobro.
        var reservarAgora = item.PecaId.HasValue &&
            (ordem.Tipo == TipoOS.ServicoDireto ||
             ordem.Status is StatusOS.EmExecucao or StatusOS.PausadaImprevisto
                 or StatusOS.ProntaParaRetirada);

        if (reservarAgora)
        {
            await _estoque.ValidarDisponibilidadeAsync(item.PecaId!.Value, item.Quantidade);
        }

        item.OrdemServicoId = ordem.Id;
        ordem.Itens.Add(item);

        if (reservarAgora)
        {
            await _estoque.ReservarAsync(item.PecaId!.Value, item.Quantidade, ordem);
            item.Reservada = true;
        }

        // Recalcula a partir dos itens, mantendo o desconto já aplicado (Etapa 3)
        var baseValor = CalcularValorTotal(ordem.Tipo, ordem.Itens);
        ordem.ValorTotal = Math.Round(
            baseValor * (1 - ordem.Desconto / 100), 2, MidpointRounding.AwayFromZero);

        await _contexto.SaveChangesAsync();
        return item;
    }

    /// <summary>
    /// Registra peça avariada com Baixa por Perda/Defeito (Etapa 4):
    /// 1) escritura o prejuízo no estoque físico com motivo obrigatório;
    /// 2) libera a reserva da peça avariada;
    /// 3) reserva outra unidade boa para a OS quando houver saldo.
    /// O item é mantido com o valor combinado — o cliente não paga nada
    /// extra pela substituição.
    /// </summary>
    public async Task<MovimentacaoEstoque> RegistrarPecaDefeituosaAsync(int ordemServicoId,
        int pecaId, int quantidade, string motivo, int usuarioId)
    {
        var ordem = await _contexto.OrdensServico
            .Include(o => o.Itens)
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (ordem.Status is StatusOS.Encerrada or StatusOS.Cancelada)
        {
            throw new ExcecaoRegraDeNegocio(
                "Baixa por Perda/Defeito permitida apenas em OS em andamento.");
        }

        if (quantidade <= 0)
        {
            throw new ExcecaoRegraDeNegocio("A quantidade deve ser maior que zero.");
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ExcecaoRegraDeNegocio(
                "O motivo da baixa por Perda/Defeito é obrigatório.");
        }

        if (!await _contexto.Usuarios.AnyAsync(u => u.Id == usuarioId))
        {
            throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");
        }

        var item = ordem.Itens.FirstOrDefault(i =>
                i.PecaId == pecaId && i.Reservada && i.Quantidade >= quantidade)
            ?? throw new ExcecaoRegraDeNegocio(
                "A peça não está reservada nesta OS para baixa por Perda/Defeito.");

        // 1) Prejuízo: unidade avariada sai do estoque físico (com motivo)
        var movimento = await _estoque.RegistrarPerdaAsync(
            pecaId, quantidade, motivo, usuarioId, ordem);

        // 2) Libera a reserva antiga do item para reavaliar a substituta
        await _estoque.EstornarAsync(pecaId, item.Quantidade, ordem);

        // 3) Reserva outra unidade boa para a OS; sem saldo disponível, a
        //    reserva fica liberada e o balcão trata a peça como encomenda.
        var peca = await _contexto.Pecas.FirstAsync(p => p.Id == pecaId);
        if (peca.SaldoDisponivel >= item.Quantidade)
        {
            await _estoque.ReservarAsync(pecaId, item.Quantidade, ordem);
        }
        else
        {
            item.Reservada = false;
        }

        await _contexto.SaveChangesAsync();
        return movimento;
    }

    /// <summary>
    /// Atribui um mecânico (perfil Mecânico) a uma OS.
    /// Etapa 5: um mecânico por OS — a nova atribuição substitui a anterior
    /// (também normaliza dados legados com múltiplas atribuições) e OS
    /// encerrada ou cancelada não pode ser (re)atribuída.
    /// </summary>
    public async Task<AtribuicaoMecanico> AtribuirMecanicoAsync(int ordemServicoId, int usuarioId)
    {
        var ordem = await _contexto.OrdensServico
            .FirstOrDefaultAsync(o => o.Id == ordemServicoId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Ordem de Serviço não encontrada.");

        if (ordem.Status is StatusOS.Encerrada or StatusOS.Cancelada)
        {
            throw new ExcecaoRegraDeNegocio(
                "Não é possível atribuir mecânico em OS encerrada ou cancelada.");
        }

        var usuario = await _contexto.Usuarios.FindAsync(usuarioId)
            ?? throw new ExcecaoRegistroNaoEncontrado("Usuário não encontrado.");

        if (usuario.Perfil != Perfil.Mecanico)
        {
            throw new ExcecaoRegraDeNegocio(
                "Apenas usuários com perfil Mecânico podem ser atribuídos a uma OS.");
        }

        // Um mecânico por OS: remove as atribuições anteriores (troca) antes
        // de gravar a nova — persistência única no final.
        var anteriores = await _contexto.AtribuicoesMecanico
            .Where(a => a.OrdemServicoId == ordemServicoId)
            .ToListAsync();
        if (anteriores.Count > 0)
        {
            _contexto.AtribuicoesMecanico.RemoveRange(anteriores);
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

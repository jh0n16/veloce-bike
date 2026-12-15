using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

/// <summary>
/// Etapa 5 — Relatórios e Alertas: faturamento por período e forma de
/// pagamento, descontos, prejuízos/garantias, produtividade por mecânico,
/// dinheiro parado e alertas de bicicleta parada + estoque crítico.
/// </summary>
public class Etapa5Tests
{
    private static (AppDbContext Contexto, OrdemServicoService Ordens,
        EstoqueService Estoque, FinanceiroService Financeiro,
        RelatorioService Relatorios, AlertaService Alertas) CriarServicos()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();

        var estoque = new EstoqueService(contexto);
        return (contexto,
            new OrdemServicoService(contexto, estoque),
            estoque,
            new FinanceiroService(contexto),
            new RelatorioService(contexto),
            new AlertaService(contexto, new PecaService(contexto)));
    }

    // --- Fixtures ---

    private static async Task<Cliente> NovoCliente(AppDbContext contexto, string nome = "João da Silva")
    {
        var cliente = new Cliente { NomeCompleto = nome, TelefoneWhatsApp = "11999990002" };
        contexto.Clientes.Add(cliente);
        await contexto.SaveChangesAsync();
        return cliente;
    }

    private static async Task<Bicicleta> NovaBicicleta(AppDbContext contexto)
    {
        var bike = new Bicicleta
        {
            Marca = "Oggi",
            Modelo = "Max",
            Cor = "Vermelha",
            DataEntrada = DateTime.Today
        };
        contexto.Bicicletas.Add(bike);
        await contexto.SaveChangesAsync();
        return bike;
    }

    private static async Task<Usuario> NovoUsuario(AppDbContext contexto, Perfil perfil = Perfil.Atendente)
    {
        var usuario = new Usuario
        {
            Nome = $"Usuario {Guid.NewGuid():N}",
            Senha = "hash",
            Perfil = perfil,
            Ativo = true
        };
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        return usuario;
    }

    private static async Task<Peca> NovaPeca(AppDbContext contexto, int quantidadeTotal,
        int estoqueMinimo = 1, decimal precoCusto = 40m, decimal precoVenda = 100m)
    {
        var peca = new Peca
        {
            Nome = $"Corrente {Guid.NewGuid():N}",
            Marca = "Shimano",
            PrecoCusto = precoCusto,
            PrecoVenda = precoVenda,
            QuantidadeTotal = quantidadeTotal,
            QuantidadeReservada = 0,
            EstoqueMinimo = estoqueMinimo
        };
        contexto.Pecas.Add(peca);
        await contexto.SaveChangesAsync();
        return peca;
    }

    private static OrdemServico NovaOS(TipoOS tipo, Cliente cliente, Bicicleta bike, Usuario usuario,
        DateOnly? previsao = null, int? originalId = null)
    {
        return new OrdemServico
        {
            Tipo = tipo,
            ClienteId = cliente.Id,
            BicicletaId = bike.Id,
            UsuarioId = usuario.Id,
            PrevisaoEntrega = previsao ?? DateOnly.FromDateTime(DateTime.Today.AddDays(2)),
            Turno = Turno.Manha,
            RelatoCliente = "Barulho na transmissão",
            Acessorios = "Suporte de garrafa",
            OrdemServicoOriginalId = originalId
        };
    }

    private static ItemOS NovoItem(TipoItemOS tipo, string descricao, int quantidade,
        decimal valorUnitario, int? pecaId = null)
    {
        return new ItemOS
        {
            Tipo = tipo,
            Descricao = descricao,
            Quantidade = quantidade,
            ValorUnitario = valorUnitario,
            PecaId = pecaId
        };
    }

    /// <summary>
    /// Cria uma OS Serviço Direto e leva até Encerrada (paga).
    /// O mecânico (quando informado) é atribuído antes do encerramento —
    /// atribuição em OS finalizada é bloqueada pela regra da Etapa 5.
    /// </summary>
    private static async Task<OrdemServico> EncerrarOSAsync(
        OrdemServicoService ordens, FinanceiroService financeiro,
        Cliente cliente, Bicicleta bike, Usuario usuario,
        List<ItemOS> itens, FormaPagamento forma = FormaPagamento.Pix,
        int? mecanicoId = null)
    {
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario), itens);
        if (mecanicoId.HasValue)
        {
            await ordens.AtribuirMecanicoAsync(os.Id, mecanicoId.Value);
        }
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, forma, os.ValorTotal, usuario.Id);
        return await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);
    }

    /// <summary>Força a data de encerramento (controle de período nos testes).</summary>
    private static async Task DefinirDataEncerramentoAsync(AppDbContext contexto, int ordemServicoId,
        DateTime dataHora)
    {
        var os = await contexto.OrdensServico.FirstAsync(o => o.Id == ordemServicoId);
        os.DataHoraEncerramento = dataHora;
        await contexto.SaveChangesAsync();
    }

    /// <summary>Força a data da última mudança de status (bikes paradas).</summary>
    private static async Task DefinirDataStatusAsync(AppDbContext contexto, int ordemServicoId,
        DateTime dataHora)
    {
        var os = await contexto.OrdensServico.FirstAsync(o => o.Id == ordemServicoId);
        os.DataHoraStatus = dataHora;
        await contexto.SaveChangesAsync();
    }

    private static readonly DateOnly Hoje = DateOnly.FromDateTime(DateTime.Today);

    // ============ FATTURAMENTO / DESCONTOS ============

    [Fact]
    public async Task Faturamento_separa_mao_de_obra_e_pecas_e_soma_desconto()
    {
        var (contexto, ordens, _, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // Bruto: 100 (peça) + 150 (mão de obra) = 250; desconto 10% → 225
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m),
                NovoItem(TipoItemOS.Servico, "Revisão", 1, 150m)
            ]);

        await financeiro.AplicarDescontoAsync(os.Id, 10m, FormaPagamento.Pix, Perfil.Dono);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, 225m, usuario.Id);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        var relatorio = await relatorios.ObterFaturamentoAsync(Hoje, Hoje, Perfil.Dono);

        Assert.Equal(150m, relatorio.MaoObra);
        Assert.Equal(100m, relatorio.Pecas);
        Assert.Equal(25m, relatorio.TotalDescontos);
        var pagamento = Assert.Single(relatorio.PorFormaPagamento);
        Assert.Equal("Pix", pagamento.Forma);
        Assert.Equal(225m, pagamento.Total);
    }

    [Fact]
    public async Task Faturamento_exclui_garantia_os_aberta_e_os_fora_do_periodo()
    {
        var (contexto, ordens, _, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // OS-A: encerrada hoje com 80 de mão de obra → entra
        var osOriginal = await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 80m)]);

        // OS-G: Retorno em Garantia com 80 de itens (valor zerado) → não entra
        var garantia = await ordens.CriarAsync(
            NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario,
                originalId: osOriginal.Id),
            [NovoItem(TipoItemOS.Servico, "Ajuste", 1, 80m)]);

        // OS-B: aberta (não encerrada) com 500 → não entra
        var aberta = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Montagem", 1, 500m)]);

        // OS-C: encerrada há 10 dias com 700 → fora do período
        var antiga = await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Pintura", 1, 700m)]);
        await DefinirDataEncerramentoAsync(contexto, antiga.Id, DateTime.Now.AddDays(-10));

        var relatorio = await relatorios.ObterFaturamentoAsync(Hoje, Hoje, Perfil.Dono);

        Assert.Equal(80m, relatorio.MaoObra);
        Assert.Equal(0m, relatorio.Pecas);
        Assert.Equal(0m, relatorio.TotalDescontos);
        var pagamento = Assert.Single(relatorio.PorFormaPagamento);
        Assert.Equal(80m, pagamento.Total); // só a OS-A (regime de encerramento)

        // Garantia criada hoje é contada no bloco de garantias, não no faturamento
        var prejuizos = await relatorios.ObterPrejuizosGarantiasAsync(Hoje, Hoje, Perfil.Dono);
        Assert.Equal(1, prejuizos.QuantidadeGarantias);
        Assert.Equal(garantia.NumeroOS, prejuizos.Garantias.Single().NumeroOS);
        Assert.True(aberta.Id > 0); // OS aberta criada sem erro
    }

    [Fact]
    public async Task Faturamento_agrupa_pagamentos_por_forma_incluindo_sinal()
    {
        var (contexto, ordens, estoque, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 0); // peça a encomendar

        // 100 (peça encomendada) + 100 (mão de obra) = 200
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id),
                NovoItem(TipoItemOS.Servico, "Instalação", 1, 100m)
            ]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);

        // Sinal de 50% da peça encomendada (100 × 50%) pago em Pix
        await financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id);

        peca = await contexto.Pecas.FirstAsync(p => p.Id == peca.Id);
        peca.QuantidadeTotal = 1;
        await contexto.SaveChangesAsync();

        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Dinheiro, 150m, usuario.Id);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        var relatorio = await relatorios.ObterFaturamentoAsync(Hoje, Hoje, Perfil.Dono);

        Assert.Equal(100m, relatorio.MaoObra);
        Assert.Equal(100m, relatorio.Pecas);
        Assert.Equal(2, relatorio.PorFormaPagamento.Count);
        Assert.Equal(50m, relatorio.PorFormaPagamento.Single(p => p.Forma == "Pix").Total);
        Assert.Equal(150m, relatorio.PorFormaPagamento.Single(p => p.Forma == "Dinheiro").Total);
        _ = estoque; // reservas da peça não afetam o relatório
    }

    [Fact]
    public async Task Periodo_padrao_e_mes_corrente_quando_nao_informado()
    {
        var (contexto, ordens, _, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // Encerrada hoje → dentro do mês corrente
        await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 90m)]);

        // Encerrada no primeiro dia do mês passado → fora do mês corrente
        var passada = await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 500m)]);
        var mesPassado = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
        await DefinirDataEncerramentoAsync(contexto, passada.Id, mesPassado);

        var relatorio = await relatorios.ObterFaturamentoAsync(null, null, Perfil.Dono);

        Assert.Equal(Hoje.Month, relatorio.Ate.Month);
        Assert.Equal(90m, relatorio.MaoObra);
    }

    // ============ PREJUÍZOS E GARANTIAS ============

    [Fact]
    public async Task Prejuizos_listam_perdas_com_custo_total_no_periodo()
    {
        var (contexto, ordens, estoque, _, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Mecanico);
        var peca = await NovaPeca(contexto, quantidadeTotal: 5, precoCusto: 40m);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        // Baixa por Perda/Defeito: 2 unidades com motivo (custo 40 cada).
        // O EstoqueService apenas registra — o chamador persiste (Etapa 4).
        await estoque.RegistrarPerdaAsync(peca.Id, 2, "Peça veio com defeito de fábrica",
            usuario.Id, os);
        await contexto.SaveChangesAsync();

        var relatorio = await relatorios.ObterPrejuizosGarantiasAsync(Hoje, Hoje, Perfil.Dono);

        var prejuizo = Assert.Single(relatorio.Prejuizos);
        Assert.Equal(2, prejuizo.Quantidade);
        Assert.Equal(40m, prejuizo.CustoUnitario);
        Assert.Equal(80m, prejuizo.CustoTotal);
        Assert.Equal(80m, relatorio.CustoTotalPrejuizos);
        Assert.Contains("defeito", prejuizo.Motivo);
        Assert.Equal(os.NumeroOS, prejuizo.NumeroOS);

        // Perda de ontem não entra no período de hoje
        var ontem = await relatorios.ObterPrejuizosGarantiasAsync(
            Hoje.AddDays(-1), Hoje.AddDays(-1), Perfil.Dono);
        Assert.Empty(ontem.Prejuizos);
        Assert.Equal(0m, ontem.CustoTotalPrejuizos);
    }

    [Fact]
    public async Task Garantias_contam_os_criadas_no_periodo_mesmo_ja_encerradas()
    {
        var (contexto, ordens, _, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var original = await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 80m)]);

        // Retorno em Garantia criado hoje (e já encerrado — conta mesmo assim)
        var garantia = await ordens.CriarAsync(
            NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario, originalId: original.Id),
            [NovoItem(TipoItemOS.Servico, "Ajuste", 1, 80m)]);
        await ordens.AlterarStatusAsync(garantia.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(garantia.Id, StatusOS.ProntaParaRetirada);
        // Garantia tem valor zerado: encerra sem pagamento
        await ordens.AlterarStatusAsync(garantia.Id, StatusOS.Encerrada);

        var noPeriodo = await relatorios.ObterPrejuizosGarantiasAsync(Hoje, Hoje, Perfil.Dono);
        Assert.Equal(1, noPeriodo.QuantidadeGarantias);
        var item = Assert.Single(noPeriodo.Garantias);
        Assert.Equal(garantia.NumeroOS, item.NumeroOS);
        Assert.Equal(StatusOS.Encerrada, item.Status);
        Assert.Equal("João da Silva", item.Cliente);

        // Fora do período → zero
        var fora = await relatorios.ObterPrejuizosGarantiasAsync(
            Hoje.AddDays(1), Hoje.AddDays(2), Perfil.Dono);
        Assert.Equal(0, fora.QuantidadeGarantias);
        Assert.Empty(fora.Garantias);
    }

    // ============ PRODUTIVIDADE E DINHEIRO PARADO ============

    [Fact]
    public async Task Produtividade_conta_os_encerradas_por_mecanico_no_periodo()
    {
        var (contexto, ordens, _, financeiro, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var mecanico1 = await NovoUsuario(contexto, Perfil.Mecanico);
        var mecanico2 = await NovoUsuario(contexto, Perfil.Mecanico);
        var mecanico3 = await NovoUsuario(contexto, Perfil.Mecanico); // sem OS
        var atendente = await NovoUsuario(contexto, Perfil.Atendente);

        Func<List<ItemOS>> item = () =>
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)];

        // 2 OS encerradas do mecânico 1 (uma fora do período).
        // Atribuição antes do encerramento (regra: OS finalizada não reatribui).
        var os1 = await EncerrarOSAsync(ordens, financeiro, cliente, bike, atendente,
            item(), mecanicoId: mecanico1.Id);

        var os2 = await EncerrarOSAsync(ordens, financeiro, cliente, bike, atendente,
            item(), mecanicoId: mecanico1.Id);

        var os3 = await EncerrarOSAsync(ordens, financeiro, cliente, bike, atendente,
            item(), mecanicoId: mecanico2.Id);

        // OS encerrada sem atribuição não conta para ninguém
        await EncerrarOSAsync(ordens, financeiro, cliente, bike, atendente, item());

        // OS do mecânico 1 encerrada fora do período não conta
        var osFora = await EncerrarOSAsync(ordens, financeiro, cliente, bike, atendente,
            item(), mecanicoId: mecanico1.Id);
        await DefinirDataEncerramentoAsync(contexto, osFora.Id, DateTime.Now.AddDays(-10));

        var relatorio = await relatorios.ObterProdutividadeAsync(Hoje, Hoje, Perfil.Dono);

        Assert.Equal(2, relatorio.OsEncerradasPorMecanico.Single(m => m.UsuarioId == mecanico1.Id).OsEncerradas);
        Assert.Equal(1, relatorio.OsEncerradasPorMecanico.Single(m => m.UsuarioId == mecanico2.Id).OsEncerradas);
        Assert.Equal(0, relatorio.OsEncerradasPorMecanico.Single(m => m.UsuarioId == mecanico3.Id).OsEncerradas);
        Assert.Equal(3, relatorio.OsEncerradasPorMecanico.Sum(m => m.OsEncerradas));
    }

    [Fact]
    public async Task Atribuicao_de_mecanico_e_unica_e_troca_substitui_o_anterior()
    {
        var (contexto, ordens, _, _, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var mecanico1 = await NovoUsuario(contexto, Perfil.Mecanico);
        var mecanico2 = await NovoUsuario(contexto, Perfil.Mecanico);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await ordens.AtribuirMecanicoAsync(os.Id, mecanico1.Id);
        await ordens.AtribuirMecanicoAsync(os.Id, mecanico2.Id); // troca

        var atribuicoes = await contexto.AtribuicoesMecanico
            .AsNoTracking()
            .Where(a => a.OrdemServicoId == os.Id)
            .ToListAsync();
        var unica = Assert.Single(atribuicoes);
        Assert.Equal(mecanico2.Id, unica.UsuarioId);

        // Dado legado com múltiplas atribuições é normalizado na próxima troca
        contexto.AtribuicoesMecanico.Add(new AtribuicaoMecanico
        {
            OrdemServicoId = os.Id,
            UsuarioId = mecanico1.Id,
            DataAtribuicao = DateTime.Now.AddDays(-3)
        });
        await contexto.SaveChangesAsync();

        await ordens.AtribuirMecanicoAsync(os.Id, mecanico1.Id);
        var normalizadas = await contexto.AtribuicoesMecanico
            .AsNoTracking()
            .Where(a => a.OrdemServicoId == os.Id)
            .ToListAsync();
        var depois = Assert.Single(normalizadas);
        Assert.Equal(mecanico1.Id, depois.UsuarioId);
    }

    [Fact]
    public async Task Atribuicao_e_bloqueada_em_os_encerrada_ou_cancelada()
    {
        var (contexto, ordens, _, financeiro, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var mecanico = await NovoUsuario(contexto, Perfil.Mecanico);

        var encerrada = await EncerrarOSAsync(ordens, financeiro, cliente, bike, usuario,
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AtribuirMecanicoAsync(encerrada.Id, mecanico.Id));

        var cancelada = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(cancelada.Id, StatusOS.Cancelada);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AtribuirMecanicoAsync(cancelada.Id, mecanico.Id));

        Assert.Empty(await contexto.AtribuicoesMecanico.ToListAsync());
    }

    [Fact]
    public async Task Dinheiro_parado_soma_orcamentos_e_bikes_prontas_ha_7_dias()
    {
        var (contexto, ordens, _, _, relatorios, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // Orçamento aguardando aprovação com 300 em itens
        await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Diagnóstico", 1, 300m)]);
        await ordens.AlterarStatusAsync(
            (await contexto.OrdensServico.FirstAsync(o =>
                o.Tipo == TipoOS.ParaOrcamento)).Id, StatusOS.AguardandoAprovacao);

        // Bike pronta exatamente 7 dias → entra (limite ≥ 7)
        var pronta7 = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 200m)]);
        await ordens.AlterarStatusAsync(pronta7.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(pronta7.Id, StatusOS.ProntaParaRetirada);
        await DefinirDataStatusAsync(contexto, pronta7.Id, DateTime.Today.AddDays(-7));

        // Bike pronta há 6 dias → não entra
        var pronta6 = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 150m)]);
        await ordens.AlterarStatusAsync(pronta6.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(pronta6.Id, StatusOS.ProntaParaRetirada);
        await DefinirDataStatusAsync(contexto, pronta6.Id, DateTime.Today.AddDays(-6));

        var relatorio = await relatorios.ObterProdutividadeAsync(null, null, Perfil.Dono);

        Assert.Equal(300m, relatorio.ValorOrcamentosAguardando);
        Assert.Equal(200m, relatorio.ValorBikesProntasParadas);
    }

    // ============ ALERTAS ============

    [Fact]
    public async Task Alertas_agrupam_itens_para_comprar_e_bikes_paradas()
    {
        var (contexto, ordens, _, _, _, alertas) = CriarServicos();
        var cliente = await NovoCliente(contexto, "Maria Souza");
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // Saldo 2 ≤ estoque mínimo 2 → item para comprar
        await NovaPeca(contexto, quantidadeTotal: 2, estoqueMinimo: 2);
        // Saldo 5 > mínimo 1 → não aparece
        await NovaPeca(contexto, quantidadeTotal: 5, estoqueMinimo: 1);

        // Bike parada há 8 dias → alerta
        var parada8 = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 200m)]);
        await ordens.AlterarStatusAsync(parada8.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(parada8.Id, StatusOS.ProntaParaRetirada);
        await DefinirDataStatusAsync(contexto, parada8.Id, DateTime.Now.AddDays(-8));

        // Bike pronta há 6 dias → sem alerta
        var pronta6 = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(pronta6.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(pronta6.Id, StatusOS.ProntaParaRetirada);
        await DefinirDataStatusAsync(contexto, pronta6.Id, DateTime.Now.AddDays(-6));

        var resultado = await alertas.ObterAlertasAsync();

        Assert.Single(resultado.ItensParaComprar);
        var parada = Assert.Single(resultado.BicicletasParadas);
        Assert.Equal(parada8.NumeroOS, parada.NumeroOS);
        Assert.Equal(8, parada.DiasParada);
        Assert.Equal("Maria Souza", parada.Cliente);
        Assert.Equal("11999990002", parada.TelefoneWhatsApp);
        Assert.Equal(200m, parada.ValorTotal);
    }

    // ============ PERMISSÕES E VALIDAÇÃO ============

    [Fact]
    public async Task Relatorios_sao_exclusivos_do_dono()
    {
        var (_, _, _, _, relatorios, alertas) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            relatorios.ObterFaturamentoAsync(Hoje, Hoje, Perfil.Atendente));
        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            relatorios.ObterPrejuizosGarantiasAsync(Hoje, Hoje, Perfil.Mecanico));
        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            relatorios.ObterProdutividadeAsync(Hoje, Hoje, Perfil.Atendente));

        // Dono acessa normalmente
        Assert.NotNull(await relatorios.ObterFaturamentoAsync(Hoje, Hoje, Perfil.Dono));

        // Alertas não têm restrição de perfil (tela inicial do balcão)
        Assert.NotNull(await alertas.ObterAlertasAsync());
    }

    [Fact]
    public async Task Periodo_invalido_retorna_erro_de_regra()
    {
        var (_, _, _, _, relatorios, _) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            relatorios.ObterFaturamentoAsync(Hoje, Hoje.AddDays(-1), Perfil.Dono));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            relatorios.ObterPrejuizosGarantiasAsync(Hoje.AddDays(5), Hoje, Perfil.Dono));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            relatorios.ObterProdutividadeAsync(Hoje, Hoje.AddDays(-1), Perfil.Dono));
    }
}

using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

/// <summary>
/// Etapa 4 — Fechamento, Sinal e Estoque:
/// sinal de 50% abatido no fechamento, estorno no cancelamento,
/// baixa definitiva no encerramento e baixa separada por Perda/Defeito.
/// </summary>
public class Etapa4Tests
{
    private static (AppDbContext Contexto, OrdemServicoService Ordens,
        EstoqueService Estoque, FinanceiroService Financeiro) CriarServicos()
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
            new FinanceiroService(contexto));
    }

    // --- Fixtures ---

    private static async Task<Cliente> NovoCliente(AppDbContext contexto)
    {
        var cliente = new Cliente { NomeCompleto = "João da Silva", TelefoneWhatsApp = "11999990002" };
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

    /// <summary>Peça com preço de custo 40 e preço de venda 100 (base do sinal de 50%).</summary>
    private static async Task<Peca> NovaPeca(AppDbContext contexto, int quantidadeTotal)
    {
        var peca = new Peca
        {
            Nome = $"Corrente {Guid.NewGuid():N}",
            Marca = "Shimano",
            PrecoCusto = 40m,
            PrecoVenda = 100m,
            QuantidadeTotal = quantidadeTotal,
            QuantidadeReservada = 0,
            EstoqueMinimo = 1
        };
        contexto.Pecas.Add(peca);
        await contexto.SaveChangesAsync();
        return peca;
    }

    private static OrdemServico NovaOS(TipoOS tipo, Cliente cliente, Bicicleta bike, Usuario usuario,
        DateOnly? previsao = null)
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
            Acessorios = "Suporte de garrafa"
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

    /// <summary>Pagamento total da OS para permitir o encerramento (regra da Etapa 4).</summary>
    private static async Task QuitarAsync(FinanceiroService financeiro, OrdemServico os, int usuarioId,
        FormaPagamento forma = FormaPagamento.Pix)
    {
        await financeiro.RegistrarPagamentoAsync(os.Id, forma, os.ValorTotal, usuarioId);
    }

    /// <summary>Simula a entrada de mercadoria encomendada (Etapa 1) somando ao estoque físico.</summary>
    private static async Task EntrarComMercadoriaAsync(AppDbContext contexto, Peca peca, int quantidade)
    {
        var pecaSalva = await contexto.Pecas.FirstAsync(p => p.Id == peca.Id);
        pecaSalva.QuantidadeTotal += quantidade;
        await contexto.SaveChangesAsync();
    }

    /// <summary>Cria uma OS Para Orçamento e leva até EmExecucao (aprovada).</summary>
    private static async Task<OrdemServico> CriarOrcamentoAprovadoAsync(
        OrdemServicoService ordens, Cliente cliente, Bicicleta bike, Usuario usuario,
        DateOnly? previsao = null, List<ItemOS>? itens = null)
    {
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario, previsao), itens);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        return os;
    }

    // ================= SINAL DE 50% =================

    [Fact]
    public async Task Sinal_de_50_por_cento_e_registrado_como_pagamento_marcado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 0); // fora de estoque

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 2, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);

        var sinal = await financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id);

        // 50% do preço de venda (100) × quantidade do item (2) = 100
        Assert.True(sinal.Id > 0);
        Assert.True(sinal.EhSinal);
        Assert.Equal(100m, sinal.ValorPago);
        Assert.Equal(FormaPagamento.Pix, sinal.Forma);

        var salvo = await contexto.Pagamentos.AsNoTracking().FirstAsync(p => p.Id == sinal.Id);
        Assert.True(salvo.EhSinal);
        Assert.Equal(os.Id, salvo.OrdemServicoId);
    }

    [Fact]
    public async Task Sinal_e_abatido_no_fechamento_e_peca_sai_do_estoque()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 0); // peça a encomendar

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id),
                NovoItem(TipoItemOS.Servico, "Instalação", 1, 100m)
            ]); // total 200

        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);

        // Sinal de 50% da peça (100 × 50% = 50) pago ao encomendar
        var sinal = await financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id);
        Assert.Equal(50m, sinal.ValorPago);

        // Encomenda chega via entrada de mercadoria e o orçamento é aprovado
        await EntrarComMercadoriaAsync(contexto, peca, 1);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);

        // Restante: 200 − 50 do sinal = 150
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Dinheiro, 150m, usuario.Id);

        var encerrada = await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);
        Assert.Equal(StatusOS.Encerrada, encerrada.Status);

        // Baixa definitiva: peça sai do estoque físico e das reservas
        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, pecaSalva.QuantidadeTotal);
        Assert.Equal(0, pecaSalva.QuantidadeReservada);

        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Baixa && m.Quantidade == 1));

        // Soma dos pagamentos (sinal incluído) bate com o total da OS
        var pagamentos = await contexto.Pagamentos.AsNoTracking()
            .Where(p => p.OrdemServicoId == os.Id)
            .ToListAsync();
        Assert.Equal(200m, pagamentos.Sum(p => p.ValorPago));
        Assert.Single(pagamentos, p => p.EhSinal);
    }

    [Fact]
    public async Task Encerramento_e_bloqueado_quando_ha_saldo_devedor()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(StatusOS.ProntaParaRetirada, salva.Status); // não avançou
        Assert.Null(salva.DataHoraEncerramento);
    }

    [Fact]
    public async Task Encerramento_com_sinal_incompleto_continua_bloqueado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 0);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id),
                NovoItem(TipoItemOS.Servico, "Instalação", 1, 100m)
            ]); // total 200

        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        await financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id); // 50
        await EntrarComMercadoriaAsync(contexto, peca, 1);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, 100m, usuario.Id); // 50+100=150 < 200

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(StatusOS.ProntaParaRetirada, salva.Status);

        // Sem baixa: a peça continua reservada até o pagamento completo
        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeTotal);
        Assert.Equal(1, pecaSalva.QuantidadeReservada);
    }

    [Fact]
    public async Task Sinal_e_rejeitado_fora_de_orcamento_sem_encomenda_ou_duplicado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // (a) Serviço Direto não tem sinal
        var servicoDireto = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarSinalAsync(servicoDireto.Id, 1, FormaPagamento.Pix, usuario.Id));

        // (b) Peça já em estoque não justifica sinal
        var pecaEmEstoque = await NovaPeca(contexto, quantidadeTotal: 1);
        var orcamentoComEstoque = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, pecaEmEstoque.Id)]);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarSinalAsync(orcamentoComEstoque.Id, pecaEmEstoque.Id,
                FormaPagamento.Pix, usuario.Id));

        // (c) Forma de pagamento inválida
        var pecaEsgotada = await NovaPeca(contexto, quantidadeTotal: 0);
        var orcamento = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, pecaEsgotada.Id)]);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarSinalAsync(orcamento.Id, pecaEsgotada.Id,
                (FormaPagamento)99, usuario.Id));

        // (d) Sinal válido uma única vez por OS
        var sinal = await financeiro.RegistrarSinalAsync(orcamento.Id, pecaEsgotada.Id,
            FormaPagamento.Pix, usuario.Id);
        Assert.Equal(50m, sinal.ValorPago);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarSinalAsync(orcamento.Id, pecaEsgotada.Id,
                FormaPagamento.Dinheiro, usuario.Id));

        var sinais = await contexto.Pagamentos.AsNoTracking()
            .Where(p => p.OrdemServicoId == orcamento.Id && p.EhSinal)
            .ToListAsync();
        Assert.Single(sinais);
    }

    [Fact]
    public async Task Sinal_em_os_encerrada_e_rejeitado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 0);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id),
                NovoItem(TipoItemOS.Servico, "Instalação", 1, 100m)
            ]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        await financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id); // 50
        await EntrarComMercadoriaAsync(contexto, peca, 1);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, 150m, usuario.Id);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarSinalAsync(os.Id, peca.Id, FormaPagamento.Pix, usuario.Id));
    }

    // ================= ESTORNO NO CANCELAMENTO =================

    [Fact]
    public async Task Cancelamento_devolve_pecas_reservadas_do_servico_direto()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        // Reserva registrada com vínculo à OS
        var reservada = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, reservada.QuantidadeReservada);
        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Reserva &&
            m.OrdemServicoId == os.Id));

        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Cancelada);

        // Estorno automático: reserva devolvida ao saldo disponível
        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, depois.QuantidadeTotal);
        Assert.Equal(0, depois.QuantidadeReservada);
        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Devolucao &&
            m.OrdemServicoId == os.Id));
    }

    [Fact]
    public async Task Cancelamento_de_orcamento_nao_aprovado_nao_mexe_no_estoque()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        // Orçamento nunca aprovado: nenhuma reserva foi feita
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Cancelada);

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, pecaSalva.QuantidadeReservada);
        Assert.Empty(await contexto.MovimentacoesEstoque.ToListAsync()); // nada foi movimentado
    }

    [Fact]
    public async Task Cancelamento_de_orcamento_aprovado_devolve_as_pecas()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        var os = await CriarOrcamentoAprovadoAsync(ordens, cliente, bike, usuario,
            itens: [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        var aprovada = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, aprovada.QuantidadeReservada);

        await ordens.AlterarStatusAsync(os.Id, StatusOS.Cancelada);

        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, depois.QuantidadeReservada);
        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Devolucao));
    }

    // ================= PERDA / DEFEITO =================

    [Fact]
    public async Task Peca_defeituosa_gera_perda_reserva_substituta_e_nao_cobra_o_cliente()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var mecanico = await NovoUsuario(contexto, Perfil.Mecanico);
        var peca = await NovaPeca(contexto, quantidadeTotal: 2); // uma boa em estoque

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id),
                NovoItem(TipoItemOS.Servico, "Instalação", 1, 50m)
            ]); // total 150
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        await ordens.RegistrarPecaDefeituosaAsync(
            os.Id, peca.Id, 1, "Quebrou na instalação", mecanico.Id);

        // Prejuízo: unidade avariada sai do estoque físico
        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeTotal);
        Assert.Equal(1, pecaSalva.QuantidadeReservada); // substituta boa reservada para a OS

        // Movimento de Perda com motivo e responsável (mecânico)
        var perda = await contexto.MovimentacoesEstoque.AsNoTracking()
            .Where(m => m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Perda)
            .ToListAsync();
        var movimento = Assert.Single(perda);
        Assert.Equal(1, movimento.Quantidade);
        Assert.Equal("Quebrou na instalação", movimento.Motivo);
        Assert.Equal(mecanico.Id, movimento.UsuarioId);
        Assert.Equal(os.Id, movimento.OrdemServicoId);

        // Item mantido com o valor combinado: cliente paga o combinado, sem cobrança extra
        var osSalva = await ordens.ObterPorIdAsync(os.Id);
        Assert.NotNull(osSalva);
        Assert.Equal(2, osSalva!.Itens.Count);
        Assert.Equal(150m, osSalva.ValorTotal);
        var itemPeca = osSalva.Itens.First(i => i.Tipo == TipoItemOS.Peca);
        Assert.Equal(100m, itemPeca.ValorUnitario);
        Assert.True(itemPeca.Reservada);
    }

    [Fact]
    public async Task Peca_defeituosa_sem_substituta_em_estoque_libera_a_reserva_sem_negativar()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1); // única unidade, reservada

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        await ordens.RegistrarPecaDefeituosaAsync(
            os.Id, peca.Id, 1, "Defeito de fábrica", usuario.Id);

        // Sem saldo para substituta: perda registrada e reserva liberada
        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, pecaSalva.QuantidadeTotal);
        Assert.Equal(0, pecaSalva.QuantidadeReservada);
        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Perda));

        var osSalva = await ordens.ObterPorIdAsync(os.Id);
        Assert.False(osSalva!.Itens.Single().Reservada);

        // Encerramento não tenta baixar a peça (não reservada) e não negativa estoque
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await QuitarAsync(financeiro, os, usuario.Id);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, depois.QuantidadeTotal);
        Assert.Equal(0, depois.QuantidadeReservada);
        Assert.False(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Baixa));
    }

    [Fact]
    public async Task Peca_defeituosa_exige_motivo_e_e_bloqueada_em_os_finalizada()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var mecanico = await NovoUsuario(contexto, Perfil.Mecanico);
        var peca = await NovaPeca(contexto, quantidadeTotal: 2);

        var aberta = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        // Motivo é obrigatório
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.RegistrarPecaDefeituosaAsync(aberta.Id, peca.Id, 1, "   ", mecanico.Id));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.RegistrarPecaDefeituosaAsync(aberta.Id, peca.Id, 1, null!, mecanico.Id));

        // OS encerrada não aceita nova baixa por perda
        await ordens.AlterarStatusAsync(aberta.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(aberta.Id, StatusOS.ProntaParaRetirada);
        await QuitarAsync(financeiro, aberta, usuario.Id);
        await ordens.AlterarStatusAsync(aberta.Id, StatusOS.Encerrada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.RegistrarPecaDefeituosaAsync(aberta.Id, peca.Id, 1, "Quebrou depois", mecanico.Id));

        // OS cancelada também não aceita
        var cancelada = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(cancelada.Id, StatusOS.Cancelada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.RegistrarPecaDefeituosaAsync(cancelada.Id, peca.Id, 1, "Quebrou", mecanico.Id));
    }

    // ================= BAIXA NO ENCERRAMENTO =================

    [Fact]
    public async Task Retorno_garantia_reserva_pecas_e_dao_baixa_no_encerramento()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        // OS original encerrada (paga) para vincular a garantia
        var original = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão geral", 1, 120m)]);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.ProntaParaRetirada);
        await QuitarAsync(financeiro, original, usuario.Id);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.Encerrada);

        var garantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        garantia.OrdemServicoOriginalId = original.Id;
        var os = await ordens.CriarAsync(
            garantia, [NovoItem(TipoItemOS.Peca, "Corrente", 1, 0m, peca.Id)]);

        // Abertura não reserva (reserva acontece ao entrar em execução)
        var naAbertura = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, naAbertura.QuantidadeReservada);

        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        var emExecucao = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, emExecucao.QuantidadeReservada);

        // Valor zerado: encerra sem pagamento e baixa a peça
        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        var encerrada = await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);
        Assert.Equal(StatusOS.Encerrada, encerrada.Status);
        Assert.Equal(0m, encerrada.ValorTotal);

        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, depois.QuantidadeTotal);
        Assert.Equal(0, depois.QuantidadeReservada);
        Assert.True(await contexto.MovimentacoesEstoque.AnyAsync(m =>
            m.PecaId == peca.Id && m.Tipo == TipoMovimentacao.Baixa));
    }

    [Fact]
    public async Task Item_adicionado_em_execucao_reserva_peca_e_entra_na_baixa()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Instalação", 1, 50m)]);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        // Peça apontada durante a execução é reservada na hora
        var item = NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id);
        item.UsuarioId = usuario.Id;
        await ordens.AdicionarItemAsync(os.Id, item);

        var reservada = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, reservada.QuantidadeReservada);

        await ordens.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await QuitarAsync(financeiro, os, usuario.Id); // 50 + 100 = 150
        await ordens.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, depois.QuantidadeTotal);
        Assert.Equal(0, depois.QuantidadeReservada);
    }

    // ================= REGRESSÃO: CONFLITO PELA ÚLTIMA UNIDADE =================

    [Fact]
    public async Task Servico_direto_bloqueia_orcamento_na_ultima_unidade()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        // SD garante a última unidade na abertura (Etapa 3)
        await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        var orcamento = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(orcamento.Id, StatusOS.AguardandoAprovacao);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AlterarStatusAsync(orcamento.Id, StatusOS.EmExecucao));

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeReservada); // reserva da SD mantida

        var orcamentoSalvo = await contexto.OrdensServico.AsNoTracking()
            .FirstAsync(o => o.Id == orcamento.Id);
        Assert.Equal(StatusOS.AguardandoAprovacao, orcamentoSalvo.Status);
    }
}

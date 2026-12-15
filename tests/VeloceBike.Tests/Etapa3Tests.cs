using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

/// <summary>
/// Etapa 3 — Fila de prioridade, trava de desconto, disputa pela última
/// unidade em estoque e registro de pagamentos.
/// </summary>
public class Etapa3Tests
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

    /// <summary>Cria uma OS Retorno em Garantia vinculada a uma OS encerrada (paga — Etapa 4).</summary>
    private static async Task<OrdemServico> CriarGarantiaAsync(
        OrdemServicoService ordens, FinanceiroService financeiro,
        Cliente cliente, Bicicleta bike, Usuario usuario,
        DateOnly? previsao = null)
    {
        var original = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão geral", 1, 120m)]);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(original.Id, FormaPagamento.Pix, 120m, usuario.Id);
        await ordens.AlterarStatusAsync(original.Id, StatusOS.Encerrada);

        var garantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario, previsao);
        garantia.OrdemServicoOriginalId = original.Id;
        return await ordens.CriarAsync(
            garantia, [NovoItem(TipoItemOS.Servico, "Retorno em garantia", 1, 0m)]);
    }

    // ================= FILA DE PRIORIDADE =================

    [Fact]
    public async Task Fila_inclui_apenas_os_em_execucao()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        // EmExecucao (deve entrar)
        var emExecucao = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(emExecucao.Id, StatusOS.EmExecucao);

        // AguardandoAvaliacao (não entra)
        await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Ajuste", 1, 50m)]);

        // ProntaParaRetirada (não entra)
        var pronta = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Troca", 1, 80m)]);
        await ordens.AlterarStatusAsync(pronta.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(pronta.Id, StatusOS.ProntaParaRetirada);

        var fila = await ordens.ObterFilaAsync();

        Assert.Single(fila);
        Assert.Equal(emExecucao.Id, fila[0].Id);
    }

    [Fact]
    public async Task Fila_ordena_servico_direto_por_hora_de_entrada_antes_dos_orcamentos()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        // Duas SDs (hoje) e um orçamento aprovado — SDs devem vir primeiro
        var sdTarde = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Serviço B", 1, 100m)]);
        await ordens.AlterarStatusAsync(sdTarde.Id, StatusOS.EmExecucao);

        var sdManha = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Serviço A", 1, 100m)]);
        await ordens.AlterarStatusAsync(sdManha.Id, StatusOS.EmExecucao);

        // Horas de entrada distintas e determinísticas
        sdTarde.DataHoraEntrada = DateTime.Now.AddHours(-1);
        sdManha.DataHoraEntrada = DateTime.Now.AddHours(-3);
        await contexto.SaveChangesAsync();

        var orcamento = await CriarOrcamentoAprovadoAsync(ordens, cliente, bike, usuario);

        var fila = await ordens.ObterFilaAsync();

        Assert.Equal(3, fila.Count);
        Assert.Equal(sdManha.Id, fila[0].Id); // entrada mais antiga primeiro
        Assert.Equal(sdTarde.Id, fila[1].Id);
        Assert.Equal(orcamento.Id, fila[2].Id); // orçamento atrás das SDs
    }

    [Fact]
    public async Task Fila_nao_inclui_servico_direto_com_previsao_futura()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var futura = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario,
                DateOnly.FromDateTime(DateTime.Today.AddDays(3))),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(futura.Id, StatusOS.EmExecucao);

        var fila = await ordens.ObterFilaAsync();

        Assert.Empty(fila);
    }

    [Fact]
    public async Task Fila_inclui_servico_direto_atrasada_e_hoje_por_hora_de_entrada()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        var atrasada = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje.AddDays(-1)),
            [NovoItem(TipoItemOS.Servico, "Atrasada", 1, 100m)]);
        await ordens.AlterarStatusAsync(atrasada.Id, StatusOS.EmExecucao);

        var deHoje = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "De hoje", 1, 100m)]);
        await ordens.AlterarStatusAsync(deHoje.Id, StatusOS.EmExecucao);

        atrasada.DataHoraEntrada = DateTime.Now.AddHours(-5);
        deHoje.DataHoraEntrada = DateTime.Now.AddHours(-1);
        await contexto.SaveChangesAsync();

        var fila = await ordens.ObterFilaAsync();

        Assert.Equal(2, fila.Count);
        Assert.Equal(atrasada.Id, fila[0].Id);
        Assert.Equal(deHoje.Id, fila[1].Id);
    }

    [Fact]
    public async Task Fila_ordena_orcamentos_por_previsao_mais_proxima()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        var orcamentoDistante = await CriarOrcamentoAprovadoAsync(
            ordens, cliente, bike, usuario, hoje.AddDays(5));
        var orcamentoProximo = await CriarOrcamentoAprovadoAsync(
            ordens, cliente, bike, usuario, hoje.AddDays(1));

        var fila = await ordens.ObterFilaAsync();

        Assert.Equal(2, fila.Count);
        Assert.Equal(orcamentoProximo.Id, fila[0].Id);
        Assert.Equal(orcamentoDistante.Id, fila[1].Id);
    }

    [Fact]
    public async Task Fila_coloca_retorno_garantia_no_fim_independente_da_previsao()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        // Garantia com previsão mais próxima que o orçamento
        var garantia = await CriarGarantiaAsync(ordens, financeiro, cliente, bike, usuario, hoje.AddDays(1));
        await ordens.AlterarStatusAsync(garantia.Id, StatusOS.EmExecucao);

        var sd = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario, hoje),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(sd.Id, StatusOS.EmExecucao);

        var orcamento = await CriarOrcamentoAprovadoAsync(
            ordens, cliente, bike, usuario, hoje.AddDays(4));

        var fila = await ordens.ObterFilaAsync();

        Assert.Equal(3, fila.Count);
        Assert.Equal(sd.Id, fila[0].Id);
        Assert.Equal(orcamento.Id, fila[1].Id);
        Assert.Equal(garantia.Id, fila[2].Id); // garantia sempre no fim
    }

    // ================= TRAVA DE DESCONTO =================

    [Fact]
    public async Task Desconto_ate_10_por_cento_em_pix_para_atendente_e_permitido()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Atendente);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m),
                NovoItem(TipoItemOS.Servico, "Troca", 1, 80m)
            ]);

        await financeiro.AplicarDescontoAsync(os.Id, 10m, FormaPagamento.Pix, Perfil.Atendente);

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(10m, salva.Desconto);
        Assert.Equal(162m, salva.ValorTotal); // 180 - 10%
    }

    [Fact]
    public async Task Desconto_ate_10_por_cento_em_dinheiro_para_atendente_e_permitido()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Atendente);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 180m)]);

        await financeiro.AplicarDescontoAsync(os.Id, 10m, FormaPagamento.Dinheiro, Perfil.Atendente);

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(162m, salva.ValorTotal);
    }

    [Fact]
    public async Task Desconto_em_cartao_de_debito_e_bloqueado_para_atendente()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Atendente);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(os.Id, 10m, FormaPagamento.CartaoDebito, Perfil.Atendente));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(0m, salva.Desconto);
        Assert.Equal(100m, salva.ValorTotal);
    }

    [Fact]
    public async Task Desconto_em_cartao_de_credito_e_bloqueado_para_atendente()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Atendente);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(os.Id, 5m, FormaPagamento.CartaoCredito, Perfil.Atendente));
    }

    [Fact]
    public async Task Desconto_acima_de_10_por_cento_para_atendente_exige_dono()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Atendente);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            financeiro.AplicarDescontoAsync(os.Id, 11m, FormaPagamento.Pix, Perfil.Atendente));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(0m, salva.Desconto);
    }

    [Fact]
    public async Task Desconto_acima_de_10_por_cento_do_dono_em_pix_e_permitido()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Dono);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 180m)]);

        await financeiro.AplicarDescontoAsync(os.Id, 30m, FormaPagamento.Pix, Perfil.Dono);

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(30m, salva.Desconto);
        Assert.Equal(126m, salva.ValorTotal); // 180 - 30%
    }

    [Fact]
    public async Task Desconto_do_dono_em_cartao_de_credito_tambem_e_bloqueado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Dono);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(os.Id, 30m, FormaPagamento.CartaoCredito, Perfil.Dono));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(0m, salva.Desconto);
    }

    [Fact]
    public async Task Desconto_do_dono_em_dinheiro_abaixo_de_10_e_permitido()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Dono);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 180m)]);

        await financeiro.AplicarDescontoAsync(os.Id, 5m, FormaPagamento.Dinheiro, Perfil.Dono);

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(171m, salva.ValorTotal); // 180 - 5%
    }

    [Fact]
    public async Task Desconto_e_editavel_recalculando_sempre_a_partir_dos_itens()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 180m)]);

        await financeiro.AplicarDescontoAsync(os.Id, 10m, FormaPagamento.Pix, Perfil.Atendente);
        await financeiro.AplicarDescontoAsync(os.Id, 20m, FormaPagamento.Pix, Perfil.Dono);

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(20m, salva.Desconto);
        Assert.Equal(144m, salva.ValorTotal); // 180 - 20% (não 162 - 20%)
    }

    [Fact]
    public async Task Desconto_e_bloqueado_apos_encerrar_ou_cancelar_a_os()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var encerrada = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(encerrada.Id, StatusOS.EmExecucao);
        await ordens.AlterarStatusAsync(encerrada.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(encerrada.Id, FormaPagamento.Pix, 100m, usuario.Id);
        await ordens.AlterarStatusAsync(encerrada.Id, StatusOS.Encerrada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(encerrada.Id, 10m, FormaPagamento.Pix, Perfil.Dono));

        var cancelada = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await ordens.AlterarStatusAsync(cancelada.Id, StatusOS.Cancelada);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(cancelada.Id, 10m, FormaPagamento.Pix, Perfil.Dono));
    }

    [Fact]
    public async Task Desconto_fora_da_faixa_zero_a_cem_e_rejeitado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(os.Id, -1m, FormaPagamento.Pix, Perfil.Dono));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.AplicarDescontoAsync(os.Id, 101m, FormaPagamento.Pix, Perfil.Dono));

        var salva = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == os.Id);
        Assert.Equal(0m, salva.Desconto);
    }

    // ================= DISPUTA PELA ÚLTIMA UNIDADE =================

    [Fact]
    public async Task Criacao_servico_direto_reserva_peca_da_ultima_unidade()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeReservada);
    }

    [Fact]
    public async Task Aprovacao_de_orcamento_reserva_as_pecas_dos_itens()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 2);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 2, 100m, peca.Id)]);

        // Antes da aprovação não há reserva
        var antes = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(0, antes.QuantidadeReservada);

        await ordens.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        await ordens.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        var depois = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(2, depois.QuantidadeReservada);
    }

    [Fact]
    public async Task Primeiro_orcamento_aprovado_fica_com_a_ultima_unidade_e_o_segundo_e_bloqueado()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        var primeiro = await CriarOrcamentoAprovadoAsync(ordens, cliente, bike, usuario,
            itens: [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        var segundo = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(segundo.Id, StatusOS.AguardandoAprovacao);

        // Aprovação do segundo orçamento é bloqueada: a peça já saiu
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AlterarStatusAsync(segundo.Id, StatusOS.EmExecucao));

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeReservada); // só o primeiro reservou

        var segundoSalvo = await contexto.OrdensServico.AsNoTracking().FirstAsync(o => o.Id == segundo.Id);
        Assert.Equal(StatusOS.AguardandoAprovacao, segundoSalvo.Status); // não avançou
        Assert.True(primeiro.Id > 0);
    }

    [Fact]
    public async Task Servico_direto_nao_toma_peca_ja_reservada_por_orcamento()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        // Orçamento aprovado reservou a última unidade
        await CriarOrcamentoAprovadoAsync(ordens, cliente, bike, usuario,
            itens: [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        // SD posterior disputando a mesma peça falha (sem preempção na Etapa 3)
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.CriarAsync(
                NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
                [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]));

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeReservada); // reserva do orçamento mantida
    }

    [Fact]
    public async Task Aprovacao_de_orcamento_e_bloqueada_quando_servico_direto_reservou_a_ultima_unidade()
    {
        var (contexto, ordens, _, _) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var peca = await NovaPeca(contexto, quantidadeTotal: 1);

        // SD reservou a última unidade
        await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);

        // Orçamento disputando não consegue reservar ao ser aprovado
        var orcamento = await ordens.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, peca.Id)]);
        await ordens.AlterarStatusAsync(orcamento.Id, StatusOS.AguardandoAprovacao);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            ordens.AlterarStatusAsync(orcamento.Id, StatusOS.EmExecucao));

        var pecaSalva = await contexto.Pecas.AsNoTracking().FirstAsync(p => p.Id == peca.Id);
        Assert.Equal(1, pecaSalva.QuantidadeReservada);
    }

    // ================= PAGAMENTOS =================

    [Fact]
    public async Task Registrar_pagamento_valido_grava_com_usuario_responsavel()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        var pagamento = await financeiro.RegistrarPagamentoAsync(
            os.Id, FormaPagamento.Pix, 100m, usuario.Id);

        Assert.True(pagamento.Id > 0);
        Assert.Equal(os.Id, pagamento.OrdemServicoId);
        Assert.Equal(FormaPagamento.Pix, pagamento.Forma);
        Assert.Equal(100m, pagamento.ValorPago);
        Assert.Equal(usuario.Id, pagamento.UsuarioId);
        Assert.True(pagamento.DataHora <= DateTime.Now);

        var salvo = await contexto.Pagamentos.AsNoTracking()
            .FirstAsync(p => p.Id == pagamento.Id);
        Assert.Equal(os.Id, salvo.OrdemServicoId);
    }

    [Fact]
    public async Task Pagamento_com_forma_invalida_ou_valor_nao_positivo_e_rejeitado()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarPagamentoAsync(os.Id, (FormaPagamento)99, 100m, usuario.Id));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, 0m, usuario.Id));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Dinheiro, -10m, usuario.Id));

        Assert.Empty(await contexto.Pagamentos.ToListAsync());
    }

    [Fact]
    public async Task Pagamento_em_os_ou_usuario_inexistente_retorna_404()
    {
        var (contexto, ordens, _, financeiro) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            financeiro.RegistrarPagamentoAsync(99999, FormaPagamento.Pix, 100m, 1));

        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var os = await ordens.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, 100m, 99999));
    }
}

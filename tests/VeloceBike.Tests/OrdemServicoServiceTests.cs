using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

public class OrdemServicoServiceTests
{
    private static (AppDbContext Contexto, OrdemServicoService Servico) CriarServico()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();
        return (contexto, new OrdemServicoService(contexto, new EstoqueService(contexto)));
    }

    private static async Task<Cliente> NovoCliente(AppDbContext contexto, string nome = "Maria Silva")
    {
        var cliente = new Cliente { NomeCompleto = nome, TelefoneWhatsApp = "11999990001" };
        contexto.Clientes.Add(cliente);
        await contexto.SaveChangesAsync();
        return cliente;
    }

    private static async Task<Bicicleta> NovaBicicleta(AppDbContext contexto)
    {
        var bike = new Bicicleta
        {
            Marca = "Caloi",
            Modelo = "Explorer",
            Cor = "Azul",
            DataEntrada = DateTime.Today
        };
        contexto.Bicicletas.Add(bike);
        await contexto.SaveChangesAsync();
        return bike;
    }

    private static async Task<Usuario> NovoUsuario(AppDbContext contexto,
        Perfil perfil = Perfil.Atendente, string? nome = null)
    {
        var usuario = new Usuario
        {
            Nome = nome ?? $"Usuario {Guid.NewGuid():N}",
            Senha = "hash",
            Perfil = perfil,
            Ativo = true
        };
        contexto.Usuarios.Add(usuario);
        await contexto.SaveChangesAsync();
        return usuario;
    }

    private static OrdemServico NovaOS(TipoOS tipo, Cliente cliente, Bicicleta bike, Usuario usuario,
        DateOnly? previsao = null, Turno? turno = null, string relato = "Barulho na transmissão")
    {
        return new OrdemServico
        {
            Tipo = tipo,
            ClienteId = cliente.Id,
            BicicletaId = bike.Id,
            UsuarioId = usuario.Id,
            PrevisaoEntrega = previsao ?? DateOnly.FromDateTime(DateTime.Today.AddDays(2)),
            Turno = turno ?? Turno.Manha,
            RelatoCliente = relato,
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

    /// <summary>
    /// Cria uma OS Serviço Direto e leva até Encerrada
    /// (Avaliação → Execução → Pronta → paga → Encerrada).
    /// Desde a Etapa 4 o encerramento exige o pagamento total.
    /// </summary>
    private static async Task<OrdemServico> CriarOSEncerrada(AppDbContext contexto, OrdemServicoService servico)
    {
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var financeiro = new FinanceiroService(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão geral", 1, 120m)]);

        await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await servico.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, os.ValorTotal, usuario.Id);
        await servico.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        return os;
    }

    // --- Criação de OS ---

    [Fact]
    public async Task Criar_servico_direto_com_itens_calcula_valor_total_e_inicia_em_avaliacao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [
                NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m),
                NovoItem(TipoItemOS.Servico, "Troca de corrente", 1, 80m)
            ]);

        Assert.True(os.Id > 0);
        Assert.Equal(1, os.NumeroOS);
        Assert.Equal(DateTime.Now.Year, os.Ano);
        Assert.Equal(StatusOS.AguardandoAvaliacao, os.Status);
        Assert.Equal(180m, os.ValorTotal);
        Assert.Equal(2, os.Itens.Count);
        Assert.True(os.DataHoraEntrada <= DateTime.Now);
        Assert.True(os.DataHoraEntrada > DateTime.Now.AddMinutes(-1));
        Assert.Equal(cliente.Id, os.ClienteId);
        Assert.Equal(bike.Id, os.BicicletaId);
        Assert.Equal(usuario.Id, os.UsuarioId);

        var osSalva = await contexto.OrdensServico
            .Include(o => o.Itens)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == os.Id);
        Assert.NotNull(osSalva);
        Assert.Equal(2, osSalva!.Itens.Count);
        Assert.Equal(180m, osSalva.ValorTotal);
    }

    [Fact]
    public async Task Criar_para_orcamento_sem_itens_entra_com_valor_zero()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        Assert.Equal(StatusOS.AguardandoAvaliacao, os.Status);
        Assert.Equal(0m, os.ValorTotal);
        Assert.Empty(os.Itens);
    }

    [Fact]
    public async Task Criar_servico_direto_sem_itens_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario)));
    }

    [Fact]
    public async Task Criar_os_com_item_de_quantidade_invalida_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
                [NovoItem(TipoItemOS.Peca, "Corrente", 0, 100m)]));
    }

    [Fact]
    public async Task Criar_os_sem_relato_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario, relato: "  ")));
    }

    [Fact]
    public async Task Criar_os_sem_previsao_de_entrega_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordem = NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario);
        ordem.PrevisaoEntrega = null;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() => servico.CriarAsync(ordem));
    }

    [Fact]
    public async Task Criar_os_sem_turno_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordem = NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario);
        ordem.Turno = null;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() => servico.CriarAsync(ordem));
    }

    [Fact]
    public async Task Criar_os_com_cliente_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordem = NovaOS(TipoOS.ParaOrcamento, new Cliente { NomeCompleto = "Fantasma" }, bike, usuario);

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() => servico.CriarAsync(ordem));
    }

    [Fact]
    public async Task Criar_os_com_bicicleta_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordem = NovaOS(TipoOS.ParaOrcamento, cliente,
            new Bicicleta { Marca = "Fantasma", Modelo = "X", DataEntrada = DateTime.Today }, usuario);

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() => servico.CriarAsync(ordem));
    }

    [Fact]
    public async Task Criar_os_com_usuario_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);

        var ordem = NovaOS(TipoOS.ParaOrcamento, cliente, bike,
            new Usuario { Nome = "Fantasma", Senha = "hash" });

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() => servico.CriarAsync(ordem));
    }

    // --- Retorno em Garantia (OS anterior encerrada há menos de 90 dias) ---

    [Fact]
    public async Task Criar_retorno_garantia_vinculado_a_os_encerrada_recente_com_valor_zerado()
    {
        var (contexto, servico) = CriarServico();
        var original = await CriarOSEncerrada(contexto, servico);
        var cliente = await NovoCliente(contexto, "João Pereira");
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto, Perfil.Mecanico, "Mecânico Teste");

        var ordemGarantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        ordemGarantia.OrdemServicoOriginalId = original.Id;

        var garantia = await servico.CriarAsync(
            ordemGarantia,
            [NovoItem(TipoItemOS.Peca, "Cubo traseiro", 1, 150m)]);

        Assert.Equal(0m, garantia.ValorTotal);
        Assert.Equal(original.Id, garantia.OrdemServicoOriginalId);
        Assert.Equal(StatusOS.AguardandoAvaliacao, garantia.Status);
    }

    [Fact]
    public async Task Criar_retorno_garantia_sem_vinculo_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario)));
    }

    [Fact]
    public async Task Criar_retorno_garantia_vinculado_a_os_nao_encerrada_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var original = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        var ordemGarantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        ordemGarantia.OrdemServicoOriginalId = original.Id;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(ordemGarantia));
    }

    [Fact]
    public async Task Criar_retorno_garantia_apos_90_dias_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var original = await CriarOSEncerrada(contexto, servico);

        var originalSalva = await contexto.OrdensServico.FindAsync(original.Id);
        originalSalva!.DataHoraEncerramento = DateTime.Now.AddDays(-91);
        await contexto.SaveChangesAsync();

        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordemGarantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        ordemGarantia.OrdemServicoOriginalId = original.Id;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CriarAsync(ordemGarantia));
    }

    [Fact]
    public async Task Criar_retorno_garantia_com_os_original_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordemGarantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        ordemGarantia.OrdemServicoOriginalId = 99999;

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            servico.CriarAsync(ordemGarantia));
    }

    // --- Numeração sequencial com reset anual ---

    [Fact]
    public async Task Numeracao_sequencial_no_mesmo_ano_e_um_dois_tres()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var primeira = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));
        var segunda = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));
        var terceira = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        Assert.Equal(1, primeira.NumeroOS);
        Assert.Equal(2, segunda.NumeroOS);
        Assert.Equal(3, terceira.NumeroOS);
        Assert.All(new[] { primeira, segunda, terceira },
            os => Assert.Equal(DateTime.Now.Year, os.Ano));
    }

    [Fact]
    public async Task Numeracao_reinicia_no_ano_novo()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // OS do ano anterior (inserida direto no banco) com número alto
        var anoAnterior = DateTime.Now.Year - 1;
        contexto.OrdensServico.Add(new OrdemServico
        {
            NumeroOS = 50,
            Ano = anoAnterior,
            DataHoraEntrada = new DateTime(anoAnterior, 6, 1, 10, 0, 0),
            Tipo = TipoOS.ServicoDireto,
            Status = StatusOS.Encerrada,
            ClienteId = cliente.Id,
            BicicletaId = bike.Id,
            UsuarioId = usuario.Id,
            DataHoraStatus = new DateTime(anoAnterior, 6, 5, 10, 0, 0),
            DataHoraEncerramento = new DateTime(anoAnterior, 6, 5, 10, 0, 0),
            RelatoCliente = "OS do ano passado"
        });
        await contexto.SaveChangesAsync();

        var nova = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));
        var seguinte = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        Assert.Equal(DateTime.Now.Year, nova.Ano);
        Assert.Equal(1, nova.NumeroOS);
        Assert.Equal(2, seguinte.NumeroOS);
    }

    // --- Fluxo de status ---

    [Fact]
    public async Task Servico_direto_avanca_para_em_execucao_sem_passar_por_aprovacao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        var atualizada = await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        Assert.Equal(StatusOS.EmExecucao, atualizada.Status);
        Assert.True(atualizada.DataHoraStatus <= DateTime.Now);
        Assert.True(atualizada.DataHoraStatus > DateTime.Now.AddMinutes(-1));
    }

    [Fact]
    public async Task Servico_direto_nao_pode_ir_para_aprovacao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao));
    }

    [Fact]
    public async Task Para_orcamento_precisa_passar_por_aprovacao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        // Não pode pular direto para execução sem aprovação do cliente
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao));

        var emAprovacao = await servico.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);
        Assert.Equal(StatusOS.AguardandoAprovacao, emAprovacao.Status);
    }

    [Fact]
    public async Task Para_orcamento_aprovado_vai_para_em_execucao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));
        await servico.AlterarStatusAsync(os.Id, StatusOS.AguardandoAprovacao);

        var emExecucao = await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        Assert.Equal(StatusOS.EmExecucao, emExecucao.Status);
    }

    [Fact]
    public async Task Pausada_por_imprevisto_sai_de_em_execucao_e_volta_para_em_execucao()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        // Pausa só a partir da execução
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.PausadaImprevisto));

        await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        var pausada = await servico.AlterarStatusAsync(os.Id, StatusOS.PausadaImprevisto);
        Assert.Equal(StatusOS.PausadaImprevisto, pausada.Status);

        // Não pode ir direto da pausa para a retirada
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada));

        var retomada = await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        Assert.Equal(StatusOS.EmExecucao, retomada.Status);
    }

    [Fact]
    public async Task Fluxo_completo_ate_encerrar_registra_data_de_encerramento()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);
        var financeiro = new FinanceiroService(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);
        await servico.AlterarStatusAsync(os.Id, StatusOS.ProntaParaRetirada);
        await financeiro.RegistrarPagamentoAsync(os.Id, FormaPagamento.Pix, os.ValorTotal, usuario.Id);
        var encerrada = await servico.AlterarStatusAsync(os.Id, StatusOS.Encerrada);

        Assert.Equal(StatusOS.Encerrada, encerrada.Status);
        Assert.NotNull(encerrada.DataHoraEncerramento);
        Assert.True(encerrada.DataHoraEncerramento <= DateTime.Now);

        // Encerrada é estado final
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao));
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.Cancelada));
    }

    [Fact]
    public async Task Cancelamento_permitido_ate_a_em_execucao_e_pronta_para_retirada_somente_encerra()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        // Cancela já na avaliação
        var naAvaliacao = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));
        var cancelada1 = await servico.AlterarStatusAsync(naAvaliacao.Id, StatusOS.Cancelada);
        Assert.Equal(StatusOS.Cancelada, cancelada1.Status);

        // Cancela em execução
        var emExecucao = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await servico.AlterarStatusAsync(emExecucao.Id, StatusOS.EmExecucao);
        var cancelada2 = await servico.AlterarStatusAsync(emExecucao.Id, StatusOS.Cancelada);
        Assert.Equal(StatusOS.Cancelada, cancelada2.Status);

        // Pronta para retirada não permite cancelamento: só avança para Encerrada
        var pronta = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await servico.AlterarStatusAsync(pronta.Id, StatusOS.EmExecucao);
        await servico.AlterarStatusAsync(pronta.Id, StatusOS.ProntaParaRetirada);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(pronta.Id, StatusOS.Cancelada));

        // Encerramento exige pagamento total (Etapa 4)
        var financeiro = new FinanceiroService(contexto);
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(pronta.Id, StatusOS.Encerrada));

        await financeiro.RegistrarPagamentoAsync(pronta.Id, FormaPagamento.Pix,
            pronta.ValorTotal, usuario.Id);
        var encerrada = await servico.AlterarStatusAsync(pronta.Id, StatusOS.Encerrada);
        Assert.Equal(StatusOS.Encerrada, encerrada.Status);

        // Encerrada é estado final
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(pronta.Id, StatusOS.EmExecucao));
    }

    [Fact]
    public async Task Transicao_invalida_volta_para_avaliacao_e_rejeitada()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);
        await servico.AlterarStatusAsync(os.Id, StatusOS.EmExecucao);

        // Execução não volta para avaliação
        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AlterarStatusAsync(os.Id, StatusOS.AguardandoAvaliacao));
    }

    [Fact]
    public async Task Alterar_status_de_os_inexistente_e_rejeitado()
    {
        var (_, servico) = CriarServico();

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            servico.AlterarStatusAsync(99999, StatusOS.EmExecucao));
    }

    // --- Itens da OS ---

    [Fact]
    public async Task Adicionar_item_recalcula_valor_total()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m)]);

        var item = NovoItem(TipoItemOS.Servico, "Troca de corrente", 1, 50m);
        item.UsuarioId = usuario.Id;
        await servico.AdicionarItemAsync(os.Id, item);

        var atualizada = await servico.ObterPorIdAsync(os.Id);
        Assert.NotNull(atualizada);
        Assert.Equal(2, atualizada!.Itens.Count);
        Assert.Equal(150m, atualizada.ValorTotal);
    }

    [Fact]
    public async Task Adicionar_item_em_os_encerrada_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var original = await CriarOSEncerrada(contexto, servico);
        var usuario = await contexto.Usuarios.FirstAsync();

        var item = NovoItem(TipoItemOS.Servico, "Serviço extra", 1, 50m);
        item.UsuarioId = usuario.Id;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AdicionarItemAsync(original.Id, item));
    }

    [Fact]
    public async Task Adicionar_item_com_quantidade_invalida_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        var item = NovoItem(TipoItemOS.Peca, "Corrente", -1, 100m);
        item.UsuarioId = usuario.Id;

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AdicionarItemAsync(os.Id, item));
    }

    [Fact]
    public async Task Adicionar_item_de_peca_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, usuario));

        var item = NovoItem(TipoItemOS.Peca, "Corrente", 1, 100m, pecaId: 99999);
        item.UsuarioId = usuario.Id;

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            servico.AdicionarItemAsync(os.Id, item));
    }

    [Fact]
    public async Task Adicionar_item_em_retorno_garantia_mantem_valor_zerado()
    {
        var (contexto, servico) = CriarServico();
        var original = await CriarOSEncerrada(contexto, servico);
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var ordemGarantia = NovaOS(TipoOS.RetornoGarantia, cliente, bike, usuario);
        ordemGarantia.OrdemServicoOriginalId = original.Id;

        var garantia = await servico.CriarAsync(ordemGarantia);

        var item = NovoItem(TipoItemOS.Peca, "Cubo traseiro", 1, 150m);
        item.UsuarioId = usuario.Id;
        await servico.AdicionarItemAsync(garantia.Id, item);

        var atualizada = await servico.ObterPorIdAsync(garantia.Id);
        Assert.NotNull(atualizada);
        Assert.Single(atualizada!.Itens);
        Assert.Equal(0m, atualizada.ValorTotal);
    }

    // --- Atribuição de mecânico ---

    [Fact]
    public async Task Atribuir_mecanico_a_os_cria_registro_com_data()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var responsavel = await NovoUsuario(contexto);
        var mecanico = await NovoUsuario(contexto, Perfil.Mecanico, "Mecânico 1");

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, responsavel));

        var atribuicao = await servico.AtribuirMecanicoAsync(os.Id, mecanico.Id);

        Assert.True(atribuicao.Id > 0);
        Assert.Equal(os.Id, atribuicao.OrdemServicoId);
        Assert.Equal(mecanico.Id, atribuicao.UsuarioId);
        Assert.True(atribuicao.DataAtribuicao <= DateTime.Now);
        Assert.True(atribuicao.DataAtribuicao > DateTime.Now.AddMinutes(-1));
    }

    [Fact]
    public async Task Atribuir_a_os_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var mecanico = await NovoUsuario(contexto, Perfil.Mecanico, "Mecânico 1");

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            servico.AtribuirMecanicoAsync(99999, mecanico.Id));
    }

    [Fact]
    public async Task Atribuir_usuario_que_nao_e_mecanico_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var responsavel = await NovoUsuario(contexto);
        var atendente = await NovoUsuario(contexto, Perfil.Atendente, "Outro Atendente");

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, responsavel));

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.AtribuirMecanicoAsync(os.Id, atendente.Id));
    }

    [Fact]
    public async Task Atribuir_usuario_inexistente_e_rejeitado()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto);
        var bike = await NovaBicicleta(contexto);
        var responsavel = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ParaOrcamento, cliente, bike, responsavel));

        await Assert.ThrowsAsync<ExcecaoRegistroNaoEncontrado>(() =>
            servico.AtribuirMecanicoAsync(os.Id, 99999));
    }

    // --- Consulta ---

    [Fact]
    public async Task Obter_por_id_retorna_os_com_itens_e_cliente()
    {
        var (contexto, servico) = CriarServico();
        var cliente = await NovoCliente(contexto, "Ana Souza");
        var bike = await NovaBicicleta(contexto);
        var usuario = await NovoUsuario(contexto);

        var os = await servico.CriarAsync(
            NovaOS(TipoOS.ServicoDireto, cliente, bike, usuario),
            [NovoItem(TipoItemOS.Servico, "Revisão", 1, 100m)]);

        var encontrada = await servico.ObterPorIdAsync(os.Id);

        Assert.NotNull(encontrada);
        Assert.Equal("Ana Souza", encontrada!.Cliente!.NomeCompleto);
        Assert.Single(encontrada.Itens);

        var todas = await servico.ObterTodasAsync();
        Assert.Contains(todas, o => o.Id == os.Id);
    }
}

using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

public class PecaServiceTests
{
    private static (AppDbContext Contexto, PecaService Servico) CriarServico()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();
        return (contexto, new PecaService(contexto));
    }

    private static Peca NovaPeca(
        string nome = "Cubo traseiro",
        int quantidadeTotal = 10,
        int quantidadeReservada = 0,
        int estoqueMinimo = 2,
        decimal precoVenda = 150m)
    {
        return new Peca
        {
            Nome = nome,
            Marca = "Shimano",
            PrecoCusto = 100m,
            PrecoVenda = precoVenda,
            QuantidadeTotal = quantidadeTotal,
            QuantidadeReservada = quantidadeReservada,
            EstoqueMinimo = estoqueMinimo
        };
    }

    // --- Cadastro ---

    [Fact]
    public async Task Cadastrar_peca_com_estoque_minimo_persiste_no_banco()
    {
        var (contexto, servico) = CriarServico();

        var peca = await servico.CadastrarAsync(NovaPeca(estoqueMinimo: 5));

        Assert.True(peca.Id > 0);
        var pecaSalva = await contexto.Pecas.FindAsync(peca.Id);
        Assert.NotNull(pecaSalva);
        Assert.Equal(5, pecaSalva!.EstoqueMinimo);
        Assert.Equal(10, pecaSalva.QuantidadeTotal);
        Assert.Equal(0, pecaSalva.QuantidadeReservada);
    }

    [Fact]
    public async Task Cadastrar_peca_sem_nome_e_rejeitada()
    {
        var (_, servico) = CriarServico();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.CadastrarAsync(NovaPeca(nome: "  ")));
    }

    // --- Alteração de preço (trava: apenas Dono) ---

    [Fact]
    public async Task Dono_pode_alterar_preco_da_peca()
    {
        var (contexto, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca());

        await servico.AlterarPrecosAsync(peca.Id, precoCusto: 120m, precoVenda: 200m, Perfil.Dono);

        var atualizada = await contexto.Pecas.FindAsync(peca.Id);
        Assert.Equal(120m, atualizada!.PrecoCusto);
        Assert.Equal(200m, atualizada.PrecoVenda);
    }

    [Fact]
    public async Task Atendente_nao_pode_alterar_preco_da_peca()
    {
        var (_, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca());

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            servico.AlterarPrecosAsync(peca.Id, 1m, 1m, Perfil.Atendente));
    }

    [Fact]
    public async Task Mecanico_nao_pode_alterar_preco_da_peca()
    {
        var (_, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca());

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            servico.AlterarPrecosAsync(peca.Id, 1m, 1m, Perfil.Mecanico));
    }

    // --- Entrada de mercadoria ---

    [Fact]
    public async Task Entrada_de_mercadoria_soma_quantidade_e_atualiza_precos()
    {
        var (contexto, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca(quantidadeTotal: 4));

        await servico.RegistrarEntradaAsync(peca.Id, quantidade: 6, Perfil.Dono,
            novoPrecoCusto: 110m, novoPrecoVenda: 180m);

        var atualizada = await contexto.Pecas.FindAsync(peca.Id);
        Assert.Equal(10, atualizada!.QuantidadeTotal);
        Assert.Equal(110m, atualizada.PrecoCusto);
        Assert.Equal(180m, atualizada.PrecoVenda);
    }

    [Fact]
    public async Task Entrada_de_mercadoria_com_quantidade_invalida_e_rejeitada()
    {
        var (_, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca());

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            servico.RegistrarEntradaAsync(peca.Id, quantidade: 0, Perfil.Dono));
    }

    [Fact]
    public async Task Entrada_de_mercadoria_feita_apenas_pelo_Dono()
    {
        var (_, servico) = CriarServico();
        var peca = await servico.CadastrarAsync(NovaPeca());

        await Assert.ThrowsAsync<ExcecaoNaoAutorizado>(() =>
            servico.RegistrarEntradaAsync(peca.Id, quantidade: 5, Perfil.Atendente));
    }

    // --- Alerta "Itens para Comprar" ---

    [Fact]
    public async Task Alerta_inclui_peca_com_saldo_igual_ao_estoque_minimo()
    {
        var (_, servico) = CriarServico();
        // saldo = 5 - 3 = 2 = estoque mínimo
        await servico.CadastrarAsync(NovaPeca(nome: "Corrente", quantidadeTotal: 5,
            quantidadeReservada: 3, estoqueMinimo: 2));

        var itens = await servico.ObterItensParaComprarAsync();

        Assert.Contains(itens, p => p.Nome == "Corrente");
    }

    [Fact]
    public async Task Alerta_inclui_peca_com_saldo_abaixo_do_estoque_minimo()
    {
        var (_, servico) = CriarServico();
        // saldo = 1 - 1 = 0 < estoque mínimo 2
        await servico.CadastrarAsync(NovaPeca(nome: "Raio", quantidadeTotal: 1,
            quantidadeReservada: 1, estoqueMinimo: 2));

        var itens = await servico.ObterItensParaComprarAsync();

        Assert.Contains(itens, p => p.Nome == "Raio");
    }

    [Fact]
    public async Task Alerta_nao_inclui_peca_com_saldo_acima_do_estoque_minimo()
    {
        var (_, servico) = CriarServico();
        // saldo = 10 - 0 = 10 > estoque mínimo 2
        await servico.CadastrarAsync(NovaPeca(nome: "Pedal", quantidadeTotal: 10, estoqueMinimo: 2));

        var itens = await servico.ObterItensParaComprarAsync();

        Assert.DoesNotContain(itens, p => p.Nome == "Pedal");
    }
}

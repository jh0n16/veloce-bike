using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Excecoes;
using VeloceBike.Api.Models;
using VeloceBike.Api.Servicos;

namespace VeloceBike.Tests;

public class CadastroClientesBicicletasTests
{
    private static (AppDbContext Contexto, ClienteService Clientes, BicicletaService Bicicletas) CriarServicos()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();
        return (contexto, new ClienteService(contexto), new BicicletaService(contexto));
    }

    // --- Clientes ---

    [Fact]
    public async Task Cadastrar_cliente_com_nome_e_whatsapp_persiste_no_banco()
    {
        var (contexto, clientes, _) = CriarServicos();

        var cliente = await clientes.CadastrarAsync(new Cliente
        {
            NomeCompleto = "João da Silva",
            TelefoneWhatsApp = "(11) 99999-0000"
        });

        Assert.True(cliente.Id > 0);
        var salvo = await contexto.Clientes.FindAsync(cliente.Id);
        Assert.NotNull(salvo);
        Assert.Equal("João da Silva", salvo!.NomeCompleto);
        Assert.Equal("(11) 99999-0000", salvo.TelefoneWhatsApp);
    }

    [Fact]
    public async Task Cadastrar_cliente_sem_nome_e_rejeitado()
    {
        var (_, clientes, _) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            clientes.CadastrarAsync(new Cliente { NomeCompleto = " ", TelefoneWhatsApp = "11" }));
    }

    [Fact]
    public async Task Cadastrar_cliente_sem_telefone_e_rejeitado()
    {
        var (_, clientes, _) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            clientes.CadastrarAsync(new Cliente { NomeCompleto = "Maria", TelefoneWhatsApp = "" }));
    }

    [Fact]
    public async Task Listar_clientes_retorna_os_cadastrados()
    {
        var (_, clientes, _) = CriarServicos();
        await clientes.CadastrarAsync(new Cliente { NomeCompleto = "Ana", TelefoneWhatsApp = "11" });
        await clientes.CadastrarAsync(new Cliente { NomeCompleto = "Bruno", TelefoneWhatsApp = "22" });

        var lista = await clientes.ObterTodosAsync();

        Assert.Equal(2, lista.Count);
    }

    // --- Bicicletas ---

    [Fact]
    public async Task Cadastrar_bicicleta_persiste_e_registra_data_de_entrada()
    {
        var (contexto, _, bicicletas) = CriarServicos();

        var antes = DateTime.Now;
        var bike = await bicicletas.CadastrarAsync(new Bicicleta
        {
            Marca = "Caloi",
            Modelo = "Explorer",
            Cor = "Vermelha"
        });
        var depois = DateTime.Now;

        Assert.True(bike.Id > 0);
        var salva = await contexto.Bicicletas.FindAsync(bike.Id);
        Assert.NotNull(salva);
        Assert.Equal("Caloi", salva!.Marca);
        Assert.Equal("Explorer", salva.Modelo);
        Assert.Equal("Vermelha", salva.Cor);
        Assert.True(salva.DataEntrada >= antes && salva.DataEntrada <= depois);
    }

    [Fact]
    public async Task Cadastrar_bicicleta_sem_marca_e_rejeitada()
    {
        var (_, _, bicicletas) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            bicicletas.CadastrarAsync(new Bicicleta { Marca = "", Modelo = "X" }));
    }

    [Fact]
    public async Task Cadastrar_bicicleta_sem_modelo_e_rejeitado()
    {
        var (_, _, bicicletas) = CriarServicos();

        await Assert.ThrowsAsync<ExcecaoRegraDeNegocio>(() =>
            bicicletas.CadastrarAsync(new Bicicleta { Marca = "Sense", Modelo = "  " }));
    }

    [Fact]
    public async Task Listar_bicicletas_retorna_as_cadastradas()
    {
        var (_, _, bicicletas) = CriarServicos();
        await bicicletas.CadastrarAsync(new Bicicleta { Marca = "Caloi", Modelo = "Explorer" });
        await bicicletas.CadastrarAsync(new Bicicleta { Marca = "Sense", Modelo = "Activ" });

        var lista = await bicicletas.ObterTodasAsync();

        Assert.Equal(2, lista.Count);
    }
}

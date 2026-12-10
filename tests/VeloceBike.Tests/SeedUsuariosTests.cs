using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Data;
using VeloceBike.Api.Models;

namespace VeloceBike.Tests;

public class SeedUsuariosTests
{
    private static AppDbContext CriarContextoEmMemoria()
    {
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        var contexto = new AppDbContext(opcoes);
        contexto.Database.OpenConnection();
        contexto.Database.EnsureCreated();
        return contexto;
    }

    [Fact]
    public void Seed_cria_5_usuarios_com_perfis_esperados()
    {
        using var contexto = CriarContextoEmMemoria();

        BancoSeed.SemearUsuarios(contexto);

        var usuarios = contexto.Usuarios.ToList();
        Assert.Equal(5, usuarios.Count);
        Assert.Equal(1, usuarios.Count(u => u.Perfil == Perfil.Dono));
        Assert.Equal(1, usuarios.Count(u => u.Perfil == Perfil.Atendente));
        Assert.Equal(3, usuarios.Count(u => u.Perfil == Perfil.Mecanico));
        Assert.All(usuarios, u => Assert.True(u.Ativo));
        Assert.All(usuarios, u => Assert.False(string.IsNullOrWhiteSpace(u.Senha)));
    }

    [Fact]
    public void Seed_e_idempotente_nao_duplica_usuarios()
    {
        using var contexto = CriarContextoEmMemoria();

        BancoSeed.SemearUsuarios(contexto);
        BancoSeed.SemearUsuarios(contexto);

        Assert.Equal(5, contexto.Usuarios.Count());
    }
}

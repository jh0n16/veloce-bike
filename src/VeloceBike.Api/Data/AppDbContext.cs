using Microsoft.EntityFrameworkCore;
using VeloceBike.Api.Models;

namespace VeloceBike.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> opcoes) : base(opcoes)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Peca> Pecas => Set<Peca>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Bicicleta> Bicicletas => Set<Bicicleta>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<Usuario>(entidade =>
        {
            entidade.ToTable("Usuarios");
            entidade.HasKey(u => u.Id);
            entidade.Property(u => u.Nome).IsRequired().HasMaxLength(120);
            entidade.Property(u => u.Senha).IsRequired().HasMaxLength(200);
            entidade.Property(u => u.Perfil).HasConversion<string>().HasMaxLength(30);
            entidade.HasIndex(u => u.Nome).IsUnique();
        });

        modelo.Entity<Peca>(entidade =>
        {
            entidade.ToTable("Pecas");
            entidade.HasKey(p => p.Id);
            entidade.Property(p => p.Nome).IsRequired().HasMaxLength(150);
            entidade.Property(p => p.Marca).HasMaxLength(100);
            entidade.Property(p => p.PrecoCusto).HasColumnType("TEXT");
            entidade.Property(p => p.PrecoVenda).HasColumnType("TEXT");
            entidade.Ignore(p => p.SaldoDisponivel);
        });

        modelo.Entity<Cliente>(entidade =>
        {
            entidade.ToTable("Clientes");
            entidade.HasKey(c => c.Id);
            entidade.Property(c => c.NomeCompleto).IsRequired().HasMaxLength(150);
            entidade.Property(c => c.TelefoneWhatsApp).IsRequired().HasMaxLength(30);
            entidade.HasIndex(c => c.NomeCompleto);
        });

        modelo.Entity<Bicicleta>(entidade =>
        {
            entidade.ToTable("Bicicletas");
            entidade.HasKey(b => b.Id);
            entidade.Property(b => b.Marca).IsRequired().HasMaxLength(100);
            entidade.Property(b => b.Modelo).IsRequired().HasMaxLength(100);
            entidade.Property(b => b.Cor).HasMaxLength(50);
            entidade.Property(b => b.DataEntrada).IsRequired();
        });
    }
}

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
    public DbSet<OrdemServico> OrdensServico => Set<OrdemServico>();
    public DbSet<ItemOS> ItensOS => Set<ItemOS>();
    public DbSet<AtribuicaoMecanico> AtribuicoesMecanico => Set<AtribuicaoMecanico>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<MovimentacaoEstoque> MovimentacoesEstoque => Set<MovimentacaoEstoque>();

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

        modelo.Entity<OrdemServico>(entidade =>
        {
            entidade.ToTable("OrdensServico");
            entidade.HasKey(o => o.Id);
            entidade.Property(o => o.NumeroOS).IsRequired();
            entidade.Property(o => o.Ano).IsRequired();
            entidade.Property(o => o.Tipo).HasConversion<string>().HasMaxLength(30);
            entidade.Property(o => o.Status).HasConversion<string>().HasMaxLength(30);
            entidade.Property(o => o.Turno).HasConversion<string>().HasMaxLength(10);
            entidade.Property(o => o.RelatoCliente).HasMaxLength(2000);
            entidade.Property(o => o.Acessorios).HasMaxLength(1000);
            entidade.Property(o => o.ValorTotal).HasColumnType("TEXT");
            entidade.Property(o => o.Desconto).HasColumnType("TEXT");
            entidade.HasIndex(o => new { o.Ano, o.NumeroOS }).IsUnique();

            entidade.HasOne(o => o.Cliente)
                .WithMany()
                .HasForeignKey(o => o.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasOne(o => o.Bicicleta)
                .WithMany()
                .HasForeignKey(o => o.BicicletaId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasOne(o => o.Usuario)
                .WithMany()
                .HasForeignKey(o => o.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasOne(o => o.OrdemServicoOriginal)
                .WithMany()
                .HasForeignKey(o => o.OrdemServicoOriginalId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasMany(o => o.Itens)
                .WithOne(i => i.OrdemServico)
                .HasForeignKey(i => i.OrdemServicoId)
                .OnDelete(DeleteBehavior.Cascade);

            entidade.HasMany(o => o.Atribuicoes)
                .WithOne(a => a.OrdemServico)
                .HasForeignKey(a => a.OrdemServicoId)
                .OnDelete(DeleteBehavior.Cascade);

            entidade.HasMany(o => o.Pagamentos)
                .WithOne(p => p.OrdemServico)
                .HasForeignKey(p => p.OrdemServicoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelo.Entity<ItemOS>(entidade =>
        {
            entidade.ToTable("ItensOS");
            entidade.HasKey(i => i.Id);
            entidade.Property(i => i.Tipo).HasConversion<string>().HasMaxLength(20);
            entidade.Property(i => i.Descricao).IsRequired().HasMaxLength(300);
            entidade.Property(i => i.ValorUnitario).HasColumnType("TEXT");

            entidade.HasOne(i => i.Peca)
                .WithMany()
                .HasForeignKey(i => i.PecaId)
                .OnDelete(DeleteBehavior.SetNull);

            entidade.HasOne(i => i.Usuario)
                .WithMany()
                .HasForeignKey(i => i.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<AtribuicaoMecanico>(entidade =>
        {
            entidade.ToTable("AtribuicoesMecanico");
            entidade.HasKey(a => a.Id);

            entidade.HasOne(a => a.Usuario)
                .WithMany()
                .HasForeignKey(a => a.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Pagamento>(entidade =>
        {
            entidade.ToTable("Pagamentos");
            entidade.HasKey(p => p.Id);
            entidade.Property(p => p.Forma).HasConversion<string>().HasMaxLength(30);
            entidade.Property(p => p.ValorPago).HasColumnType("TEXT");

            entidade.HasOne(p => p.Usuario)
                .WithMany()
                .HasForeignKey(p => p.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<MovimentacaoEstoque>(entidade =>
        {
            entidade.ToTable("MovimentacoesEstoque");
            entidade.HasKey(m => m.Id);
            entidade.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
            entidade.Property(m => m.Motivo).HasMaxLength(500);
            entidade.HasIndex(m => m.DataHora);

            entidade.HasOne(m => m.Peca)
                .WithMany()
                .HasForeignKey(m => m.PecaId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasOne(m => m.Usuario)
                .WithMany()
                .HasForeignKey(m => m.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);

            entidade.HasOne(m => m.OrdemServico)
                .WithMany()
                .HasForeignKey(m => m.OrdemServicoId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

using Lancamentos.Application;
using Lancamentos.Domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Lancamentos.Infrastructure;

public sealed class LancamentosDbContext(DbContextOptions<LancamentosDbContext> options)
    : DbContext(options), IUnidadeDeTrabalho
{
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();

    public Task SalvarAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var lancamento = modelBuilder.Entity<Lancamento>();
        lancamento.ToTable("lancamentos");
        lancamento.HasKey(x => x.Id);
        lancamento.Property(x => x.Id).ValueGeneratedNever();
        lancamento.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(10);
        lancamento.Property(x => x.Valor).HasPrecision(18, 2);
        lancamento.Property(x => x.Data);
        lancamento.Property(x => x.Descricao).HasMaxLength(Lancamento.TamanhoMaximoDescricao);
        lancamento.Property(x => x.CriadoEm);
        lancamento.Ignore(x => x.ValorComSinal);
        lancamento.HasIndex(x => new { x.Data, x.Id });

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}

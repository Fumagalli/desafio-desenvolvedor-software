using Consolidado.Domain;
using Microsoft.EntityFrameworkCore;

namespace Consolidado.Infrastructure;

public sealed class ConsolidadoDbContext(DbContextOptions<ConsolidadoDbContext> options) : DbContext(options)
{
    public DbSet<SaldoDiario> Saldos => Set<SaldoDiario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var saldo = modelBuilder.Entity<SaldoDiario>();
        saldo.ToTable("saldo_diario");
        saldo.HasKey(x => x.Data);
        saldo.Property(x => x.Data).HasColumnName("data").ValueGeneratedNever();
        saldo.Property(x => x.TotalCreditos).HasColumnName("total_creditos").HasPrecision(20, 2);
        saldo.Property(x => x.TotalDebitos).HasColumnName("total_debitos").HasPrecision(20, 2);
        saldo.Ignore(x => x.Saldo);

        var processada = modelBuilder.Entity<MensagemProcessada>();
        processada.ToTable("mensagens_processadas");
        processada.HasKey(x => x.LancamentoId);
        processada.Property(x => x.LancamentoId).HasColumnName("lancamento_id").ValueGeneratedNever();
    }
}

internal sealed class MensagemProcessada
{
    public Guid LancamentoId { get; set; }
}

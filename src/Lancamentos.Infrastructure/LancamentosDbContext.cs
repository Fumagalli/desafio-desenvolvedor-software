using Lancamentos.Application;
using Lancamentos.Domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lancamentos.Infrastructure;

public sealed class LancamentosDbContext(DbContextOptions<LancamentosDbContext> options)
    : DbContext(options), IUnidadeDeTrabalho
{
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();

    private const string RestricaoChaveIdempotencia = "pk_chaves_idempotencia";
    private const string IndiceDoEstorno = "ix_lancamentos_estorno_de";

    public DbSet<ChaveIdempotencia> ChavesIdempotencia => Set<ChaveIdempotencia>();

    public async Task SalvarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: RestricaoChaveIdempotencia
        })
        {
            ChangeTracker.Clear();
            throw new ChaveIdempotenciaDuplicadaException(erro);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IndiceDoEstorno
        })
        {
            ChangeTracker.Clear();
            throw new EstornoDuplicadoException(erro);
        }
    }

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
        lancamento.Property(x => x.Origem).HasMaxLength(Lancamento.TamanhoMaximoOrigem);
        lancamento.Property(x => x.EstornoDe);
        lancamento.HasIndex(x => x.EstornoDe).IsUnique().HasFilter("\"EstornoDe\" IS NOT NULL").HasDatabaseName(IndiceDoEstorno);
        lancamento.Ignore(x => x.ValorComSinal);
        lancamento.HasIndex(x => new { x.Data, x.Id });

        var chave = modelBuilder.Entity<ChaveIdempotencia>();
        chave.ToTable("chaves_idempotencia");
        chave.HasKey(x => x.Chave).HasName(RestricaoChaveIdempotencia);
        chave.Property(x => x.Chave).HasMaxLength(Application.ChaveIdempotencia.TamanhoMaximo);
        chave.Property(x => x.Impressao).HasMaxLength(64);
        chave.Property(x => x.LancamentoId);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}

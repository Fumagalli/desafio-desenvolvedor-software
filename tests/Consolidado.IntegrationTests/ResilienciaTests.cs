using System.Data.Common;
using Consolidado.Application;
using Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class ResilienciaTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly FalhaTransitoriaNoSaldo _falha = new();
    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Consolidado"] = _postgres.GetConnectionString(),
                ["ConnectionStrings:RabbitMq"] = "amqp://guest:guest@localhost:5672"
            })
            .Build();
        _services = new ServiceCollection()
            .AddLogging()
            .AddInfraestrutura(configuracao)
            .ConfigureDbContext<ConsolidadoDbContext>(options => options.AddInterceptors(_falha))
            .BuildServiceProvider();
        await _services.AplicarMigracoesAsync();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Falha_transitoria_no_meio_da_transacao_e_repetida_por_inteiro()
    {
        var data = new DateOnly(2026, 12, 18);
        var evento = new LancamentoRegistrado(Guid.CreateVersion7(), data, TipoLancamento.Credito, 10m, DateTimeOffset.UtcNow);
        await using var escopo = _services.CreateAsyncScope();

        var aplicado = await escopo.ServiceProvider.GetRequiredService<AplicarLancamentoHandler>()
            .ExecutarAsync(evento, CancellationToken.None);

        Assert.True(aplicado);
        Assert.Equal(1, _falha.Disparos);
        var saldo = await escopo.ServiceProvider.GetRequiredService<ISaldoRepository>().ObterAsync(data, CancellationToken.None);
        Assert.Equal(10m, saldo!.Saldo);
    }

    private sealed class FalhaTransitoriaNoSaldo : DbCommandInterceptor
    {
        public int Disparos { get; private set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Disparos == 0 && command.CommandText.Contains("INSERT INTO saldo_diario"))
            {
                Disparos++;
                throw new NpgsqlException("Conexão perdida.", new TimeoutException());
            }

            return ValueTask.FromResult(result);
        }
    }
}

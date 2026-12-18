using FluxoCaixa.Contracts;
using System.Diagnostics;
using Lancamentos.Application;
using Lancamentos.Domain;
using Lancamentos.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit.Abstractions;

namespace Lancamentos.IntegrationTests;

public sealed class OutboxSobConcorrenciaTests(ITestOutputHelper saida) : IAsyncLifetime
{
    private const int Total = 1000;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Entrega_todos_os_eventos_gravados_por_escritas_concorrentes()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Lancamentos"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMq"] = _rabbit.GetConnectionString()
        });
        builder.Services.AddInfraestrutura(builder.Configuration);
        using var host = builder.Build();
        await host.Services.AplicarMigracoesAsync();
        await host.StartAsync();
        var relogio = Stopwatch.StartNew();

        await Parallel.ForEachAsync(
            Enumerable.Range(0, Total),
            new ParallelOptions { MaxDegreeOfParallelism = 50 },
            async (_, cancellationToken) =>
            {
                await using var escopo = host.Services.CreateAsyncScope();
                var handler = escopo.ServiceProvider.GetRequiredService<RegistrarLancamentoHandler>();
                await handler.ExecutarAsync(
                    new RegistrarLancamentoCommand(TipoLancamento.Credito, 1m, DateOnly.FromDateTime(DateTime.UtcNow), null),
                    cancellationToken);
            });

        saida.WriteLine($"gravados em {relogio.Elapsed.TotalSeconds:F1}s");
        var naFila = 0;

        while (naFila < Total && relogio.Elapsed < TimeSpan.FromSeconds(60))
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            naFila = await ContarNaFilaAsync();
            saida.WriteLine($"{relogio.Elapsed.TotalSeconds:F0}s: {naFila}");
        }

        Assert.Equal(Total, naFila);
        await host.StopAsync();
    }

    private async Task<int> ContarNaFilaAsync()
    {
        var resultado = await _rabbit.ExecAsync(["rabbitmqctl", "-q", "list_queues", "name", "messages", "--no-table-headers"]);
        return resultado.Stdout
            .Split('\n')
            .Select(linha => linha.Split('\t'))
            .Where(colunas => colunas[0] == "consolidado-lancamento-registrado")
            .Select(colunas => int.Parse(colunas[1].Trim()))
            .FirstOrDefault();
    }
}

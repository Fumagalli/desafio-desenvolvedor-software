using Consolidado.Application;
using FluxoCaixa.Contracts;
using Consolidado.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class ConsolidacaoIdempotenteTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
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
            .BuildServiceProvider();
        await _services.AplicarMigracoesAsync();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Mensagem_duplicada_nao_soma_duas_vezes()
    {
        var data = new DateOnly(2026, 12, 18);
        var evento = Evento(data, TipoLancamento.Credito, 10m);

        Assert.True(await AplicarAsync(evento));
        Assert.False(await AplicarAsync(evento));

        Assert.Equal(10m, await SaldoAsync(data));
    }

    [Fact]
    public async Task Falha_no_meio_da_transacao_nao_marca_a_mensagem()
    {
        var data = new DateOnly(2026, 12, 20);
        var evento = Evento(data, TipoLancamento.Credito, 10m);

        await Assert.ThrowsAnyAsync<Exception>(() => AplicarAsync(evento with { Valor = 10_000_000_000_000_000_000m }));

        Assert.True(await AplicarAsync(evento));
        Assert.Equal(10m, await SaldoAsync(data));
    }

    [Fact]
    public async Task Lancamentos_concorrentes_no_mesmo_dia_somam_todos()
    {
        var data = new DateOnly(2026, 12, 19);
        var eventos = Enumerable.Range(0, 20)
            .Select(i => Evento(data, i % 2 == 0 ? TipoLancamento.Credito : TipoLancamento.Debito, i % 2 == 0 ? 10m : 3m));

        await Task.WhenAll(eventos.Select(AplicarAsync));

        Assert.Equal(70m, await SaldoAsync(data));
    }

    private static LancamentoRegistrado Evento(DateOnly data, TipoLancamento tipo, decimal valor) =>
        new(Guid.CreateVersion7(), data, tipo, valor, DateTimeOffset.UtcNow);

    private async Task<bool> AplicarAsync(LancamentoRegistrado evento)
    {
        await using var escopo = _services.CreateAsyncScope();
        var handler = escopo.ServiceProvider.GetRequiredService<AplicarLancamentoHandler>();
        return await handler.ExecutarAsync(evento, CancellationToken.None);
    }

    private async Task<decimal> SaldoAsync(DateOnly data)
    {
        await using var escopo = _services.CreateAsyncScope();
        var repositorio = escopo.ServiceProvider.GetRequiredService<ISaldoRepository>();
        return (await repositorio.ObterAsync(data, CancellationToken.None))!.Saldo;
    }
}

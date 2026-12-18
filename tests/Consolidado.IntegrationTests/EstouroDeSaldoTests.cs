using Consolidado.Application;
using Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class EstouroDeSaldoTests : IAsyncLifetime
{
    private const string FilaDeErro = Filas.ConsolidadoLancamentoRegistrado + "_error";
    private static readonly DateOnly Data = new(2026, 12, 18);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();
    private readonly Registro _registro = new();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Estouro_numerico_vai_direto_para_a_fila_de_erro_com_log_e_o_dia_continua_somando()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Consolidado"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMq"] = _rabbit.GetConnectionString()
        });
        builder.Logging.AddProvider(_registro);
        builder.Services.AddInfraestrutura(builder.Configuration);
        builder.Services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
        using var host = builder.Build();
        await host.Services.AplicarMigracoesAsync();
        await host.StartAsync();
        var bus = host.Services.GetRequiredService<IBus>();
        var grande = new LancamentoRegistrado(
            Guid.CreateVersion7(), Data, TipoLancamento.Credito, 10_000_000_000_000_000_000m, DateTimeOffset.UtcNow);

        await bus.Publish(grande);
        await AguardarAsync(async () => await ContarNaFilaDeErroAsync() == 1);
        await bus.Publish(grande with { LancamentoId = Guid.CreateVersion7(), Valor = 10m });

        await AguardarAsync(async () =>
        {
            await using var escopo = host.Services.CreateAsyncScope();
            var saldo = await escopo.ServiceProvider.GetRequiredService<ISaldoRepository>().ObterAsync(Data, CancellationToken.None);
            return saldo?.Saldo == 10m;
        });
        Assert.Contains(_registro.Erros, erro => erro.Contains(grande.LancamentoId.ToString()) && erro.Contains("excede"));
        await host.StopAsync();
    }

    private async Task<uint> ContarNaFilaDeErroAsync()
    {
        await using var conexao = await new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();
        await using var canal = await conexao.CreateChannelAsync();

        try
        {
            return (await canal.QueueDeclarePassiveAsync(FilaDeErro)).MessageCount;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException erro) when (erro.ShutdownReason?.ReplyCode == 404)
        {
            return 0;
        }
    }

    private static async Task AguardarAsync(Func<Task<bool>> condicao)
    {
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        while (!await condicao())
            await Task.Delay(TimeSpan.FromMilliseconds(500), prazo.Token);
    }

    private sealed class Registro : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Erros { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
                Erros.Enqueue(formatter(state, exception));
        }

        public void Dispose()
        {
        }
    }
}

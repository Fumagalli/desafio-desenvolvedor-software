using Consolidado.Application;
using Consolidado.Domain;
using Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class ReprocessamentoConsolidaSaldoTests : IAsyncLifetime
{
    private const string FilaDeErro = Filas.ConsolidadoLancamentoRegistrado + "_error";
    private static readonly TimeSpan PrazoDasRetentativas = TimeSpan.FromMinutes(3);
    private static readonly DateOnly Data = new(2026, 12, 18);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Mensagem_reprocessada_da_fila_de_erro_entra_no_saldo_uma_unica_vez()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Consolidado"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMq"] = _rabbit.GetConnectionString()
        });
        builder.Services.AddInfraestrutura(builder.Configuration);
        builder.Services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
        using var host = builder.Build();
        await host.Services.AplicarMigracoesAsync();
        await host.StartAsync();
        var bus = host.Services.GetRequiredService<IBus>();
        var reprocessador = host.Services.GetRequiredService<ReprocessadorFilaDeErro>();
        var evento = new LancamentoRegistrado(Guid.CreateVersion7(), Data, TipoLancamento.Credito, 10m, DateTimeOffset.UtcNow);

        await ExecutarSqlAsync(host, "ALTER TABLE saldo_diario RENAME TO saldo_diario_indisponivel");
        await bus.Publish(evento);
        await AguardarAsync(async () => await ContarAsync(FilaDeErro) == 1);
        await ExecutarSqlAsync(host, "ALTER TABLE saldo_diario_indisponivel RENAME TO saldo_diario");

        Assert.Null(await ObterSaldoAsync(host));

        Assert.Equal(1, await reprocessador.ReprocessarAsync(CancellationToken.None));
        await AguardarAsync(async () => await ObterSaldoAsync(host) is not null);

        await bus.Publish(evento);
        await Task.Delay(TimeSpan.FromSeconds(3));

        Assert.Equal(10m, (await ObterSaldoAsync(host))!.Saldo);
        Assert.Equal(0u, await ContarAsync(FilaDeErro));
        await host.StopAsync();
    }

    private static async Task ExecutarSqlAsync(IHost host, string sql)
    {
        await using var escopo = host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ConsolidadoDbContext>().Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<SaldoDiario?> ObterSaldoAsync(IHost host)
    {
        await using var escopo = host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ISaldoRepository>().ObterAsync(Data, CancellationToken.None);
    }

    private async Task<uint> ContarAsync(string fila)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) };
        await using var conexao = await fabrica.CreateConnectionAsync();
        await using var canal = await conexao.CreateChannelAsync();

        try
        {
            return (await canal.QueueDeclarePassiveAsync(fila)).MessageCount;
        }
        catch (RabbitMQ.Client.Exceptions.OperationInterruptedException erro) when (erro.ShutdownReason?.ReplyCode == 404)
        {
            return 0;
        }
    }

    private static async Task AguardarAsync(Func<Task<bool>> condicao)
    {
        using var prazo = new CancellationTokenSource(PrazoDasRetentativas);

        while (!await condicao())
            await Task.Delay(TimeSpan.FromSeconds(1), prazo.Token);
    }
}

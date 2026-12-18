using System.Text;
using Consolidado.Application;
using Consolidado.Domain;
using Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class PoliticaDeRetentativaTests : IAsyncLifetime
{
    private const string Fila = Filas.ConsolidadoLancamentoRegistrado;
    private const string FilaDeErro = Fila + "_error";
    private static readonly TimeSpan PrazoSemRetentativa = TimeSpan.FromSeconds(15);

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();
    private readonly RepositorioIndisponivel _repositorio = new();
    private IHost _host = null!;

    public async Task InitializeAsync()
    {
        await _rabbit.StartAsync();
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Consolidado"] = "Host=localhost",
            ["ConnectionStrings:RabbitMq"] = _rabbit.GetConnectionString()
        });
        builder.Services.AddInfraestrutura(builder.Configuration);
        builder.Services.AddScoped<ISaldoRepository>(_ => _repositorio);
        builder.Services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
        _host = builder.Build();
        await _host.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Falha_de_infraestrutura_e_retentada()
    {
        await PublicarAsync(10m);

        await AguardarAsync(() => Task.FromResult(_repositorio.Tentativas >= 3));
    }

    [Fact]
    public async Task Erro_de_dominio_vai_direto_para_a_fila_de_erro()
    {
        await PublicarAsync(0m);

        await AguardarAsync(async () => await ContarNaFilaDeErroAsync() == 1);
    }

    [Fact]
    public async Task Tipo_desconhecido_vai_direto_para_a_fila_de_erro()
    {
        var corpo = """{"messageType":["urn:message:FluxoCaixa.Contracts:LancamentoRegistrado"],"message":{"lancamentoId":"019415f0-0000-7000-8000-000000000001","data":"2026-12-18","tipo":"Outro","valor":10,"registradoEm":"2026-12-18T12:00:00+00:00"}}""";
        await using var conexao = await ConectarAsync();
        await using var canal = await conexao.CreateChannelAsync();
        await canal.BasicPublishAsync(
            string.Empty, Fila, true,
            new BasicProperties { ContentType = "application/vnd.masstransit+json" },
            Encoding.UTF8.GetBytes(corpo));

        await AguardarAsync(async () => await ContarNaFilaDeErroAsync() == 1);
    }

    private Task PublicarAsync(decimal valor) =>
        _host.Services.GetRequiredService<IBus>().Publish(new LancamentoRegistrado(
            Guid.CreateVersion7(), new DateOnly(2026, 12, 18), TipoLancamento.Credito, valor, DateTimeOffset.UtcNow));

    private Task<IConnection> ConectarAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();

    private async Task<uint> ContarNaFilaDeErroAsync()
    {
        await using var conexao = await ConectarAsync();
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
        using var prazo = new CancellationTokenSource(PrazoSemRetentativa);

        while (!await condicao())
            await Task.Delay(TimeSpan.FromMilliseconds(500), prazo.Token);
    }

    private sealed class RepositorioIndisponivel : ISaldoRepository
    {
        private int _tentativas;

        public int Tentativas => Volatile.Read(ref _tentativas);

        public Task<bool> AplicarAsync(Movimento movimento, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _tentativas);
            throw new ArgumentException("Falha simulada de infraestrutura.");
        }

        public Task<SaldoDiario?> ObterAsync(DateOnly data, CancellationToken cancellationToken) =>
            Task.FromResult<SaldoDiario?>(null);
    }
}

using Consolidado.Infrastructure;
using FluxoCaixa.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class ReprocessamentoFilaDeErroTests : IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public Task InitializeAsync() => _rabbit.StartAsync();

    public Task DisposeAsync() => _rabbit.DisposeAsync().AsTask();

    [Fact]
    public async Task Move_mensagens_da_fila_de_erro_para_a_fila_do_consumidor()
    {
        const string fila = Filas.ConsolidadoLancamentoRegistrado;
        const string filaDeErro = fila + "_error";
        var configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:RabbitMq"] = _rabbit.GetConnectionString() })
            .Build();
        var reprocessador = new ReprocessadorFilaDeErro(configuracao, NullLogger<ReprocessadorFilaDeErro>.Instance);
        Assert.Equal(0, await reprocessador.ReprocessarAsync(CancellationToken.None));

        await using var conexao = await new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();
        await using var canal = await conexao.CreateChannelAsync();
        await canal.QueueDeclareAsync(fila, durable: true, exclusive: false, autoDelete: false);
        await canal.QueueDeclareAsync(filaDeErro, durable: true, exclusive: false, autoDelete: false);
        await canal.BasicPublishAsync(string.Empty, filaDeErro, "a"u8.ToArray());
        await canal.BasicPublishAsync(string.Empty, filaDeErro, "b"u8.ToArray());
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.Equal(2, await reprocessador.ReprocessarAsync(CancellationToken.None));

        Assert.Equal(2u, (await canal.QueueDeclarePassiveAsync(fila)).MessageCount);
        Assert.Equal(0u, (await canal.QueueDeclarePassiveAsync(filaDeErro)).MessageCount);
    }
}

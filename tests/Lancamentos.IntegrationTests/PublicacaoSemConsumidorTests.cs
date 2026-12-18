using FluxoCaixa.Contracts;
using Lancamentos.Application;
using Lancamentos.Domain;
using Lancamentos.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Lancamentos.IntegrationTests;

public sealed class PublicacaoSemConsumidorTests : IAsyncLifetime
{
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
    public async Task Evento_fica_retido_na_fila_mesmo_sem_consolidado()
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

        await using (var escopo = host.Services.CreateAsyncScope())
        {
            var handler = escopo.ServiceProvider.GetRequiredService<RegistrarLancamentoHandler>();
            await handler.ExecutarAsync(
                new RegistrarLancamentoCommand(TipoLancamento.Credito, 10m, DateOnly.FromDateTime(DateTime.UtcNow), null),
                CancellationToken.None);
        }

        Assert.Equal("1", await AguardarMensagemAsync());
        await host.StopAsync();
    }

    private async Task<string> AguardarMensagemAsync()
    {
        var total = string.Empty;

        for (var tentativa = 0; tentativa < 30 && total != "1"; tentativa++)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            var resultado = await _rabbit.ExecAsync(["rabbitmqctl", "-q", "list_queues", "name", "messages", "--no-table-headers"]);
            total = resultado.Stdout
                .Split('\n')
                .Select(linha => linha.Split('\t'))
                .Where(colunas => colunas[0] == "consolidado-lancamento-registrado")
                .Select(colunas => colunas[1].Trim())
                .FirstOrDefault() ?? string.Empty;
        }

        return total;
    }
}

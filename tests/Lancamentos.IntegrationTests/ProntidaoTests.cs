using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Lancamentos.IntegrationTests;

public sealed class ProntidaoTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    private string _conexaoRabbit = string.Empty;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        _conexaoRabbit = _rabbit.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Broker_fora_nao_tira_o_lancamentos_de_prontidao()
    {
        await _rabbit.StopAsync();
        await using var fabrica = CriarFabrica();
        using var cliente = fabrica.CreateClient();
        await Task.Delay(TimeSpan.FromSeconds(10));

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task Banco_fora_derruba_o_ready_e_o_live_continua_no_ar()
    {
        await using var fabrica = CriarFabrica();
        using var cliente = fabrica.CreateClient();
        await AguardarAsync(cliente, HttpStatusCode.OK);

        await _postgres.StopAsync();

        await AguardarAsync(cliente, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health")).StatusCode);
    }

    private WebApplicationFactory<Program> CriarFabrica()
    {
        var rabbit = _conexaoRabbit;
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", rabbit));
    }

    private static async Task AguardarAsync(HttpClient cliente, HttpStatusCode esperado)
    {
        var obtido = default(HttpStatusCode);

        for (var tentativa = 0; tentativa < 60 && obtido != esperado; tentativa++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            using var resposta = await cliente.GetAsync("/health/ready");
            obtido = resposta.StatusCode;
        }

        Assert.Equal(esperado, obtido);
    }
}

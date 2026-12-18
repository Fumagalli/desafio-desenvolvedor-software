using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class ProntidaoTests : IAsyncLifetime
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

    [Theory]
    [InlineData("rabbitmq")]
    [InlineData("postgres")]
    public async Task Ready_acusa_dependencia_fora_e_live_continua_no_ar(string dependencia)
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Consolidado", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", _rabbit.GetConnectionString()));
        using var cliente = fabrica.CreateClient();
        await AguardarAsync(cliente, HttpStatusCode.OK);

        await (dependencia == "rabbitmq" ? _rabbit.StopAsync() : _postgres.StopAsync());

        await AguardarAsync(cliente, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/health")).StatusCode);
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

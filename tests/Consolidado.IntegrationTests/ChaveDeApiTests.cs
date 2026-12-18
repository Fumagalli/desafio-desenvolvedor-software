using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class ChaveDeApiTests : IAsyncLifetime
{
    private const string Chave = "chave-de-teste";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Theory]
    [InlineData(Chave, null, HttpStatusCode.Unauthorized)]
    [InlineData(Chave, "errada", HttpStatusCode.Unauthorized)]
    [InlineData(Chave, Chave, HttpStatusCode.OK)]
    [InlineData("", "", HttpStatusCode.Unauthorized)]
    public async Task Reprocessamento_exige_a_chave_configurada(string configurada, string? enviada, HttpStatusCode esperado)
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Consolidado", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", _rabbit.GetConnectionString())
            .UseSetting("Admin:ApiKey", configurada));
        using var cliente = fabrica.CreateClient();
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, "/admin/dlq/reprocessar");

        if (enviada is not null)
            requisicao.Headers.Add("X-Api-Key", enviada);

        using var resposta = await cliente.SendAsync(requisicao);

        Assert.Equal(esperado, resposta.StatusCode);
    }
}

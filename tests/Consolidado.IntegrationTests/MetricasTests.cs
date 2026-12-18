using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class MetricasTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Expoe_metricas_de_http_e_de_runtime_no_formato_prometheus()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:Consolidado", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:5672"));
        using var cliente = fabrica.CreateClient();
        await cliente.GetStringAsync("/openapi/v1.json");

        var metricas = await cliente.GetStringAsync("/metrics");

        Assert.Contains("http_server_request_duration_seconds", metricas);
        Assert.Contains("dotnet_gc_", metricas);
    }
}

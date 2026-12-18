using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class DocumentacaoTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Expoe_openapi_e_swagger_em_producao()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:Consolidado", _postgres.GetConnectionString()));
        using var cliente = fabrica.CreateClient();

        var documento = await cliente.GetStringAsync("/openapi/v1.json");
        var swagger = await cliente.GetStringAsync("/swagger/index.html");

        Assert.Contains("/saldos/{data}", documento);
        Assert.Contains("2026-12-18", documento);
        Assert.Contains("swagger-ui", swagger);
        Assert.Contains("\"400\"", documento);
        Assert.Contains("\"429\"", documento);
    }
}

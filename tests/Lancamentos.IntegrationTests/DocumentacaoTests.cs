using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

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
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString()));
        using var cliente = fabrica.CreateClient();

        var documento = await cliente.GetStringAsync("/openapi/v1.json");
        var swagger = await cliente.GetStringAsync("/swagger/index.html");

        Assert.Contains("/lancamentos", documento);
        Assert.Contains("Venda no", documento);
        Assert.Contains("swagger-ui", swagger);
        foreach (var trecho in new[] { "\"Credito\"", "\"Debito\"", "\"201\"", "\"Location\"", "\"400\"", "\"404\"" })
            Assert.Contains(trecho, documento);
    }
}

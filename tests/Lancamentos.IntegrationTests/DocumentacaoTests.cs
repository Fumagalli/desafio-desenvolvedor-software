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

    [Fact]
    public async Task Documenta_o_estorno_com_os_codigos_de_resposta()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString()));
        using var cliente = fabrica.CreateClient();

        var documento = System.Text.Json.JsonDocument.Parse(await cliente.GetStringAsync("/openapi/v1.json"));
        var operacao = documento.RootElement.GetProperty("paths").GetProperty("/lancamentos/{id}/estorno").GetProperty("post");

        Assert.Equal("Estorna um lançamento", operacao.GetProperty("summary").GetString());
        Assert.False(string.IsNullOrWhiteSpace(operacao.GetProperty("description").GetString()));
        foreach (var codigo in new[] { "201", "200", "404", "422", "429" })
            Assert.True(operacao.GetProperty("responses").TryGetProperty(codigo, out _), codigo);
    }

    [Fact]
    public async Task Estorno_divide_o_limite_do_registro()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("LimiteDeLancamentos:PorSegundo", "2"));
        using var cliente = fabrica.CreateClient();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => cliente.PostAsync($"/lancamentos/{Guid.NewGuid()}/estorno", null)));

        Assert.Contains(respostas, r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests);
    }
}

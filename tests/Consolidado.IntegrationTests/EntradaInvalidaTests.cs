using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class EntradaInvalidaTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private WebApplicationFactory<Consolidado.Api.ProxiesConhecidos> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var postgres = _postgres.GetConnectionString();
        _fabrica = new WebApplicationFactory<Consolidado.Api.ProxiesConhecidos>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Consolidado", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:1")
            .UseSetting("Admin:ApiKey", "chave-de-teste"));
        _cliente = _fabrica.CreateClient();
        _cliente.DefaultRequestHeaders.Add("X-Api-Key", "chave-de-teste");
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private static async Task AfirmarErroNoCampoAsync(HttpResponseMessage resposta, string campo)
    {
        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var motivo = corpo.GetProperty("errors").GetProperty(campo)[0].GetString();
        Assert.False(string.IsNullOrWhiteSpace(motivo));
    }

    [Theory]
    [InlineData("/saldos/abc")]
    [InlineData("/saldos/2026-13-45")]
    [InlineData("/admin/reconciliacao/abc")]
    public async Task Data_de_rota_invalida_informa_o_campo(string url)
    {
        using var resposta = await _cliente.GetAsync(url);

        await AfirmarErroNoCampoAsync(resposta, "data");
    }
}

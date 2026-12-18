using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

public sealed class EntradaInvalidaTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private WebApplicationFactory<Lancamentos.Api.ProxiesConhecidos> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var postgres = _postgres.GetConnectionString();
        _fabrica = new WebApplicationFactory<Lancamentos.Api.ProxiesConhecidos>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", postgres)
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
    [InlineData("""{"tipo":"X","valor":1,"data":"2026-12-18"}""", "tipo")]
    [InlineData("""{"tipo":"Credito","valor":"abc","data":"2026-12-18"}""", "valor")]
    [InlineData("""{"tipo":"Credito","valor":1,"data":"abc"}""", "data")]
    [InlineData("nada", "corpo")]
    [InlineData("""{"tipo":""", "tipo")]
    [InlineData("", "corpo")]
    public async Task Corpo_invalido_informa_o_campo(string json, string campo)
    {
        using var resposta = await _cliente.PostAsync("/lancamentos", new StringContent(json, Encoding.UTF8, "application/json"));

        await AfirmarErroNoCampoAsync(resposta, campo);
    }

    [Theory]
    [InlineData("/lancamentos", "data")]
    [InlineData("/lancamentos?data=abc", "data")]
    [InlineData("/lancamentos/totais", "data")]
    [InlineData("/lancamentos?data=2026-12-18&pagina=abc", "pagina")]
    public async Task Query_ausente_ou_mal_formada_informa_o_campo(string url, string campo)
    {
        using var resposta = await _cliente.GetAsync(url);

        await AfirmarErroNoCampoAsync(resposta, campo);
    }
}

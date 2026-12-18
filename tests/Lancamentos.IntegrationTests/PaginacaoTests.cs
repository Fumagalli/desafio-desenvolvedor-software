using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

public sealed class PaginacaoTests : IAsyncLifetime
{
    private static readonly string Data = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var postgres = _postgres.GetConnectionString();
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:1"));
        _cliente = _fabrica.CreateClient();

        for (var valor = 1; valor <= 3; valor++)
            (await _cliente.PostAsJsonAsync("/lancamentos", new { tipo = "Credito", valor, data = Data })).EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Cabecalhos_informam_o_total_e_a_proxima_pagina()
    {
        using var primeira = await _cliente.GetAsync($"/lancamentos?data={Data}&tamanho=2");
        var proximo = Assert.Single(primeira.Headers.GetValues("Link"));
        using var segunda = await _cliente.GetAsync(new Uri(primeira.RequestMessage!.RequestUri!, Alvo(proximo, "next")));

        Assert.Equal("3", Assert.Single(primeira.Headers.GetValues("X-Total-Count")));
        Assert.Equal($"<?data={Data}&pagina=2&tamanho=2>; rel=\"next\"", proximo);
        Assert.Equal(1, (await segunda.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
        Assert.Equal("3", Assert.Single(segunda.Headers.GetValues("X-Total-Count")));
        Assert.Equal($"<?data={Data}&pagina=1&tamanho=2>; rel=\"prev\"", Assert.Single(segunda.Headers.GetValues("Link")));
    }

    [Fact]
    public async Task Pagina_unica_nao_tem_link()
    {
        using var resposta = await _cliente.GetAsync($"/lancamentos?data={Data}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.False(resposta.Headers.Contains("Link"));
    }

    [Fact]
    public async Task OpenApi_declara_os_cabecalhos_da_lista()
    {
        var documento = await _cliente.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var cabecalhos = documento.GetProperty("paths").GetProperty("/lancamentos").GetProperty("get")
            .GetProperty("responses").GetProperty("200").GetProperty("headers");

        Assert.True(cabecalhos.TryGetProperty("X-Total-Count", out _));
        Assert.True(cabecalhos.TryGetProperty("Link", out _));
    }

    [Theory]
    [InlineData("tamanho=0", "tamanho")]
    [InlineData("tamanho=201", "tamanho")]
    [InlineData("pagina=0", "pagina")]
    [InlineData("pagina=-1", "pagina")]
    public async Task Paginacao_fora_do_limite_devolve_400(string consulta, string campo)
    {
        using var resposta = await _cliente.GetAsync($"/lancamentos?data={Data}&{consulta}");
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(corpo.GetProperty("errors").GetProperty(campo)[0].GetString()));
    }

    [Theory]
    [InlineData("tamanho=200")]
    [InlineData("pagina=2147483647&tamanho=200")]
    public async Task Paginacao_no_limite_e_aceita(string consulta)
    {
        using var resposta = await _cliente.GetAsync($"/lancamentos?data={Data}&{consulta}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static string Alvo(string link, string relacao)
    {
        Assert.EndsWith($"rel=\"{relacao}\"", link);
        return link[(link.IndexOf('<') + 1)..link.IndexOf('>')];
    }
}

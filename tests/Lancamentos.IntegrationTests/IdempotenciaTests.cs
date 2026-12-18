using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Lancamentos.IntegrationTests;

public sealed class IdempotenciaTests : IAsyncLifetime
{
    private static readonly string Data = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        var postgres = _postgres.GetConnectionString();
        var rabbit = _rabbit.GetConnectionString();
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", rabbit));
        _cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Fact]
    public async Task Mesma_chave_e_mesmo_corpo_devolvem_a_mesma_resposta_sem_novo_lancamento()
    {
        using var primeira = await EnviarAsync("venda-1", 10m);
        using var segunda = await EnviarAsync("venda-1", 10.00m);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.Equal(await primeira.Content.ReadAsStringAsync(), await segunda.Content.ReadAsStringAsync());
        Assert.Equal(primeira.Headers.Location, segunda.Headers.Location);
        Assert.Equal(1, await ContarLancamentosAsync());
    }

    [Fact]
    public async Task Mesma_chave_com_corpo_diferente_devolve_422()
    {
        using var primeira = await EnviarAsync("venda-2", 10m);
        using var segunda = await EnviarAsync("venda-2", 11m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, segunda.StatusCode);
        Assert.Equal(1, await ContarLancamentosAsync());
    }

    [Fact]
    public async Task Requisicoes_simultaneas_com_a_mesma_chave_criam_um_lancamento_e_um_evento()
    {
        var respostas = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => EnviarAsync("venda-3", 10m)));

        Assert.All(respostas, resposta => Assert.Equal(HttpStatusCode.Created, resposta.StatusCode));
        Assert.Single(respostas.Select(resposta => resposta.Headers.Location).Distinct());
        Assert.Equal(1, await ContarLancamentosAsync());
        await Task.Delay(TimeSpan.FromSeconds(5));
        var filas = await _rabbit.ExecAsync(["rabbitmqctl", "-q", "list_queues", "name", "messages", "--no-table-headers"]);
        Assert.Contains("consolidado-lancamento-registrado\t1", filas.Stdout);
    }

    [Fact]
    public async Task Origem_e_gravada_devolvida_e_faz_parte_do_corpo()
    {
        using var primeira = await EnviarAsync("venda-4", 10m, "painel");
        using var repetida = await EnviarAsync("venda-4", 10m, "painel");
        using var diferente = await EnviarAsync("venda-4", 10m, "caixa");
        var gravado = await _cliente.GetFromJsonAsync<JsonElement>(primeira.Headers.Location!.ToString());

        Assert.Equal(HttpStatusCode.Created, repetida.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, diferente.StatusCode);
        Assert.Equal("painel", gravado.GetProperty("origem").GetString());
    }

    [Fact]
    public async Task Descricao_com_barra_nao_se_confunde_com_a_origem()
    {
        using var primeira = await _cliente.SendAsync(Requisicao("venda-5", new { tipo = "Credito", valor = 1m, data = Data, descricao = "venda|painel" }));
        using var diferente = await _cliente.SendAsync(Requisicao("venda-5", new { tipo = "Credito", valor = 1m, data = Data, descricao = "venda", origem = "painel" }));

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, diferente.StatusCode);
    }

    private static HttpRequestMessage Requisicao(string chave, object corpo)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Post, "/lancamentos") { Content = JsonContent.Create(corpo) };
        requisicao.Headers.Add("Idempotency-Key", chave);
        return requisicao;
    }

    [Fact]
    public async Task Sem_chave_cada_requisicao_cria_um_lancamento()
    {
        using var primeira = await EnviarAsync(null, 10m);
        using var segunda = await EnviarAsync(null, 10m);

        Assert.Equal(2, await ContarLancamentosAsync());
    }

    [Fact]
    public async Task Chave_longa_demais_devolve_400()
    {
        using var resposta = await EnviarAsync(new string('a', 201), 10m);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    private async Task<HttpResponseMessage> EnviarAsync(string? chave, decimal valor, string? origem = null)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, "/lancamentos")
        {
            Content = JsonContent.Create(new { tipo = "Credito", valor, data = Data, origem })
        };

        if (chave is not null)
            requisicao.Headers.Add("Idempotency-Key", chave);

        return await _cliente.SendAsync(requisicao);
    }

    private async Task<int> ContarLancamentosAsync() =>
        (await _cliente.GetFromJsonAsync<JsonElement>($"/lancamentos?data={Data}")).GetArrayLength();
}

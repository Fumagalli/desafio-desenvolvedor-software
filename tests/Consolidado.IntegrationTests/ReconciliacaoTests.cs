using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Consolidado.Application;
using FluxoCaixa.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Consolidado.IntegrationTests;

public sealed class ReconciliacaoTests : IAsyncLifetime
{
    private const string Chave = "chave-de-teste";
    private const string Rota = "/admin/reconciliacao/2026-12-18";
    private static readonly DateOnly Data = new(2026, 12, 18);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4-management-alpine").Build();
    private readonly LancamentosFalso _lancamentos = new();
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        var postgres = _postgres.GetConnectionString();
        var rabbit = _rabbit.GetConnectionString();
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Consolidado", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", rabbit)
            .UseSetting("Lancamentos:Url", "http://lancamentos")
            .UseSetting("Admin:ApiKey", Chave)
            .ConfigureTestServices(services => services.ConfigureHttpClientDefaults(
                http => http.ConfigurePrimaryHttpMessageHandler(() => _lancamentos))));
        _cliente = _fabrica.CreateClient();

        await using var escopo = _fabrica.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<AplicarLancamentoHandler>().ExecutarAsync(
            new LancamentoRegistrado(Guid.CreateVersion7(), Data, TipoLancamento.Credito, 10m, DateTimeOffset.UtcNow),
            CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    [Theory]
    [InlineData(10, 0, "ok")]
    [InlineData(25, 0, "divergente")]
    [InlineData(15, 5, "divergente")]
    public async Task Compara_o_saldo_consolidado_com_os_lancamentos(int creditos, int debitos, string situacao)
    {
        _lancamentos.Responder = () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new TotaisDoDia(Data, creditos, debitos))
        };

        using var resposta = await ConsultarAsync(Chave);
        var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(situacao, corpo.GetProperty("situacao").GetString());
        Assert.Equal(10m, corpo.GetProperty("consolidado").GetProperty("saldo").GetDecimal());
        Assert.Equal(creditos - debitos, corpo.GetProperty("lancamentos").GetProperty("saldo").GetDecimal());
        Assert.Equal("http://lancamentos/lancamentos/totais?data=2026-12-18", _lancamentos.UltimoEndereco);
    }

    [Fact]
    public async Task Lancamentos_indisponivel_devolve_502()
    {
        _lancamentos.Responder = () => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        using var resposta = await ConsultarAsync(Chave);

        Assert.Equal(HttpStatusCode.BadGateway, resposta.StatusCode);
    }

    [Fact]
    public async Task Sem_a_chave_devolve_401()
    {
        using var resposta = await ConsultarAsync(null);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Openapi_declara_a_chave_nas_rotas_administrativas()
    {
        var documento = await _cliente.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var esquema = documento.GetProperty("components").GetProperty("securitySchemes").GetProperty("ApiKey");

        Assert.Equal("X-Api-Key", esquema.GetProperty("name").GetString());
        var situacoes = documento.GetProperty("components").GetProperty("schemas")
            .GetProperty("SituacaoReconciliacao").GetProperty("enum").EnumerateArray().Select(x => x.GetString());
        Assert.Equal(["ok", "divergente"], situacoes);
        foreach (var (rota, verbo) in new[] { ("/admin/dlq/reprocessar", "post"), ("/admin/reconciliacao/{data}", "get") })
            Assert.True(documento.GetProperty("paths").GetProperty(rota).GetProperty(verbo)
                .GetProperty("security")[0].TryGetProperty("ApiKey", out _));
    }

    private async Task<HttpResponseMessage> ConsultarAsync(string? chave)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, Rota);

        if (chave is not null)
            requisicao.Headers.Add("X-Api-Key", chave);

        return await _cliente.SendAsync(requisicao);
    }

    private sealed class LancamentosFalso : HttpMessageHandler
    {
        public Func<HttpResponseMessage> Responder { get; set; } = () => new HttpResponseMessage(HttpStatusCode.NotFound);
        public string? UltimoEndereco { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            UltimoEndereco = request.RequestUri!.ToString();
            return Task.FromResult(Responder());
        }
    }
}

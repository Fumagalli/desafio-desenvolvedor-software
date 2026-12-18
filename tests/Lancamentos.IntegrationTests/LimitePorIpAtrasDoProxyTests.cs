using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

public sealed class LimitePorIpAtrasDoProxyTests : IAsyncLifetime
{
    private const string Proxy = "172.22.0.9";
    private const string ForaDaRede = "203.0.113.9";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var postgres = _postgres.GetConnectionString();
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:1")
            .UseSetting("LimiteDeLancamentos:PorSegundo", "5")
            .ConfigureTestServices(services => services.AddSingleton<IStartupFilter, IpDeConexao>()));
        _cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Clientes_atras_do_proxy_tem_cotas_separadas()
    {
        var rajada = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => EnviarAsync(Proxy, "198.51.100.1")));
        var outro = await EnviarAsync(Proxy, "198.51.100.2");

        Assert.Contains(HttpStatusCode.TooManyRequests, rajada);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, outro);
    }

    [Fact]
    public async Task Cabecalho_forjado_fora_da_rede_confiavel_e_ignorado()
    {
        var rajada = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => EnviarAsync(ForaDaRede, $"198.51.100.{i}")));

        Assert.Contains(HttpStatusCode.TooManyRequests, rajada);
    }

    [Fact]
    public async Task So_o_ultimo_salto_do_cabecalho_vale()
    {
        var rajada = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => EnviarAsync(Proxy, $"198.51.100.{i}, 192.0.2.7")));

        Assert.Contains(HttpStatusCode.TooManyRequests, rajada);
    }

    private async Task<HttpStatusCode> EnviarAsync(string conexao, string encaminhadoPor)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Post, "/lancamentos") { Content = JsonContent.Create(new { }) };
        requisicao.Headers.Add(IpDeConexao.Cabecalho, conexao);
        requisicao.Headers.Add("X-Forwarded-For", encaminhadoPor);
        using var resposta = await _cliente.SendAsync(requisicao);
        return resposta.StatusCode;
    }

    private sealed class IpDeConexao : IStartupFilter
    {
        public const string Cabecalho = "X-Teste-Conexao";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((contexto, proximo) =>
            {
                contexto.Connection.RemoteIpAddress = IPAddress.Parse(contexto.Request.Headers[Cabecalho].ToString());
                return proximo(contexto);
            });
            next(app);
        };
    }
}

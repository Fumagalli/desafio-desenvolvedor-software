using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

public sealed class LimitesDeEntradaTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Rajada_acima_do_limite_recebe_429_e_as_leituras_continuam()
    {
        await using var fabrica = CriarFabrica().WithWebHostBuilder(builder =>
            builder.UseSetting("LimiteDeLancamentos:PorSegundo", "5"));
        using var cliente = fabrica.CreateClient();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => cliente.PostAsJsonAsync("/lancamentos", new { })));

        Assert.Contains(respostas, resposta => resposta.StatusCode == HttpStatusCode.TooManyRequests);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/lancamentos?data=2026-12-18")).StatusCode);
    }

    [Fact]
    public async Task Corpo_acima_de_16_KB_e_recusado()
    {
        await using var fabrica = CriarFabrica();
        fabrica.UseKestrel(0);
        using var cliente = fabrica.CreateClient();

        using var resposta = await cliente.PostAsJsonAsync(
            "/lancamentos",
            new { tipo = "Credito", valor = 1m, data = DateOnly.FromDateTime(DateTime.UtcNow), descricao = new string('a', 20 * 1024) });

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, resposta.StatusCode);
    }

    private WebApplicationFactory<Program> CriarFabrica() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:1"));
}

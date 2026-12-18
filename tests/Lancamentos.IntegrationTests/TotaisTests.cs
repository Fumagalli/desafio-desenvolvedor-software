using System.Net.Http.Json;
using FluxoCaixa.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

public sealed class TotaisTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Soma_creditos_e_debitos_apenas_da_data_pedida()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:5672"));
        using var cliente = fabrica.CreateClient();

        foreach (var (tipo, valor, data) in new[] { ("Credito", 10m, "2026-12-18"), ("Credito", 5.5m, "2026-12-18"), ("Debito", 3m, "2026-12-18"), ("Credito", 99m, "2026-12-19") })
            (await cliente.PostAsJsonAsync("/lancamentos", new { tipo, valor, data })).EnsureSuccessStatusCode();

        Assert.Equal(
            new TotaisDoDia(new DateOnly(2026, 12, 18), 15.5m, 3m),
            await cliente.GetFromJsonAsync<TotaisDoDia>("/lancamentos/totais?data=2026-12-18"));
        Assert.Equal(
            new TotaisDoDia(new DateOnly(2026, 12, 20), 0m, 0m),
            await cliente.GetFromJsonAsync<TotaisDoDia>("/lancamentos/totais?data=2026-12-20"));
    }
}

using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using OpenTelemetry.Trace;
using Testcontainers.PostgreSql;

namespace Lancamentos.IntegrationTests;

[CollectionDefinition(nameof(ObservabilidadeDoOutboxTests), DisableParallelization = true)]
public sealed class SemParalelismo;

[Collection(nameof(ObservabilidadeDoOutboxTests))]
public sealed class ObservabilidadeDoOutboxTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly List<Activity> _spans = [];
    private WebApplicationFactory<Program> _fabrica = null!;
    private HttpClient _cliente = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        var postgres = _postgres.GetConnectionString();
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Lancamentos", postgres)
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:1")
            .ConfigureTestServices(services => services.ConfigureOpenTelemetryTracerProvider(
                tracing => tracing.AddInMemoryExporter(_spans))));
        _cliente = _fabrica.CreateClient();
    }

    public async Task DisposeAsync()
    {
        await _fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task Sql_sem_pai_nao_gera_trace_e_dentro_da_requisicao_continua()
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        await RegistrarAsync();
        await Task.Delay(TimeSpan.FromSeconds(2));

        var sql = Copiar().Where(span => span.Source.Name == "Npgsql").ToList();

        Assert.NotEmpty(sql);
        Assert.DoesNotContain(sql, span => span.ParentSpanId == default);
    }

    [Fact]
    public async Task Metricas_acusam_mensagens_paradas_no_outbox()
    {
        await RegistrarAsync();
        await Task.Delay(TimeSpan.FromSeconds(6));

        var metricas = await _cliente.GetStringAsync("/metrics");

        Assert.True(Valor(metricas, "outbox_pendentes") >= 1, metricas);
        Assert.True(Valor(metricas, "outbox_idade_mais_antiga_segundos") >= 5, metricas);
    }

    private static double Valor(string metricas, string nome)
    {
        var linha = Regex.Match(metricas, $@"^{nome}(\{{[^}}]*\}})? (?<valor>[0-9.eE+]+)", RegexOptions.Multiline);
        return linha.Success ? double.Parse(linha.Groups["valor"].Value, CultureInfo.InvariantCulture) : -1;
    }

    private List<Activity> Copiar()
    {
        lock (_spans)
            return [.. _spans];
    }

    private async Task RegistrarAsync() =>
        (await _cliente.PostAsJsonAsync("/lancamentos", new { tipo = "Credito", valor = 1m, data = "2026-12-18" }))
            .EnsureSuccessStatusCode();
}

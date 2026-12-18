using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

namespace Consolidado.IntegrationTests;

public sealed class LogsTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Logs_saem_em_json_com_os_escopos_e_o_trace()
    {
        await using var fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Consolidado", _postgres.GetConnectionString())
            .UseSetting("ConnectionStrings:RabbitMq", "amqp://guest:guest@localhost:5672"));
        var servicos = fabrica.Services;

        Assert.Equal(ConsoleFormatterNames.Json, servicos.GetRequiredService<IOptions<ConsoleLoggerOptions>>().Value.FormatterName);
        Assert.True(servicos.GetRequiredService<IOptions<JsonConsoleFormatterOptions>>().Value.IncludeScopes);
        Assert.True(servicos.GetRequiredService<IOptions<LoggerFactoryOptions>>().Value
            .ActivityTrackingOptions.HasFlag(ActivityTrackingOptions.TraceId));
    }
}

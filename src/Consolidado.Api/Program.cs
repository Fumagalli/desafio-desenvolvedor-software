using System.Threading.RateLimiting;
using Consolidado.Api;
using Consolidado.Application;
using Consolidado.Domain;
using Consolidado.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Fluxo de Caixa - Consolidado";
    return Task.CompletedTask;
}));
builder.Services.AddHealthChecks().AddDbContextCheck<ConsolidadoDbContext>(tags: ["ready"]);

const string PoliticaSaldos = "saldos";

builder.Services.AddOutputCache(options =>
    options.AddPolicy(PoliticaSaldos, policy => policy.Expire(TimeSpan.FromSeconds(5))));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter(PoliticaSaldos, limiter =>
    {
        limiter.PermitLimit = 200;
        limiter.Window = TimeSpan.FromSeconds(1);
        limiter.QueueLimit = 100;
    });
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseOutputCache();
app.MapGet("/saldos/{data}", async (DateOnly data, ISaldoRepository repositorio, CancellationToken cancellationToken) =>
    Results.Ok(await repositorio.ObterAsync(data, cancellationToken) ?? SaldoDiario.SemMovimento(data)))
    .WithSummary("Consulta o saldo consolidado do dia")
    .WithDescription("Data no formato yyyy-MM-dd, por exemplo 2026-12-18. Dia sem lançamentos devolve saldo zero. A resposta fica em cache por 5 segundos.")
    .Produces<SaldoDiario>()
    .ProducesProblem(StatusCodes.Status400BadRequest)
    .ProducesProblem(StatusCodes.Status429TooManyRequests)
    .RequireRateLimiting(PoliticaSaldos)
    .CacheOutput(PoliticaSaldos);
app.MapPost("/admin/dlq/reprocessar", async (ReprocessadorFilaDeErro reprocessador, CancellationToken cancellationToken) =>
    Results.Ok(new { movidas = await reprocessador.ReprocessarAsync(cancellationToken) }))
    .WithSummary("Devolve as mensagens da fila de erro para o consumidor")
    .WithDescription("Operação administrativa: exige o cabeçalho X-Api-Key. A idempotência evita soma em duplicidade.")
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .AddEndpointFilter<ChaveDeApi>();
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Consolidado v1"));
app.MapPrometheusScrapingEndpoint();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResultStatusCodes = { [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable }
});

await app.Services.AplicarMigracoesAsync();
await app.RunAsync();

public partial class Program;

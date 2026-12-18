using System.Threading.RateLimiting;
using Lancamentos.Api;
using Lancamentos.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservabilidade();
builder.AddProxiesConfiaveis();

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16 * 1024);

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<EntradaInvalidaHandler>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Fluxo de Caixa - Lançamentos";
    return Task.CompletedTask;
}));
builder.Services.AddHealthChecks().AddDbContextCheck<LancamentosDbContext>(tags: ["banco"]);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(LancamentoEndpoints.PoliticaDeRegistro, contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("LimiteDeLancamentos:PorSegundo", 100),
            Window = TimeSpan.FromSeconds(1),
            QueueLimit = 0
        }));
});

var app = builder.Build();

app.UseProxiesConfiaveis();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.MapLancamentos();
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Lançamentos v1"));
app.MapPrometheusScrapingEndpoint();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("banco") });

await app.Services.AplicarMigracoesAsync();
await app.RunAsync();

public partial class Program;

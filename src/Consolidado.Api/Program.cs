using System.Threading.RateLimiting;
using Consolidado.Application;
using Consolidado.Domain;
using Consolidado.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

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
    .RequireRateLimiting(PoliticaSaldos)
    .CacheOutput(PoliticaSaldos);
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

await app.Services.AplicarMigracoesAsync();
await app.RunAsync();

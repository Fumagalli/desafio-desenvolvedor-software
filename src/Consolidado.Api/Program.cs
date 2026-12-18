using Consolidado.Application;
using Consolidado.Domain;
using Consolidado.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapGet("/saldos/{data}", async (DateOnly data, ISaldoRepository repositorio, CancellationToken cancellationToken) =>
    Results.Ok(await repositorio.ObterAsync(data, cancellationToken) ?? SaldoDiario.SemMovimento(data)));
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

await app.Services.AplicarMigracoesAsync();
await app.RunAsync();

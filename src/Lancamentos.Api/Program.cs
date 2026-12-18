using System.Text.Json.Serialization;
using Lancamentos.Api;
using Lancamentos.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfraestrutura(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapLancamentos();
app.MapGet("/health", () => Results.Ok());

await app.Services.AplicarMigracoesAsync();
await app.RunAsync();

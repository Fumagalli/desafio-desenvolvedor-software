using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Painel;
using Painel.Servicos;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
    Timeout = TimeSpan.FromSeconds(10)
});

builder.Services.AddScoped<LancamentosApi>();
builder.Services.AddScoped<EnvioDeLancamento>();
builder.Services.AddScoped<ConsolidadoApi>();
builder.Services.AddScoped<AutoscalerApi>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PainelDoDia>();

await builder.Build().RunAsync();

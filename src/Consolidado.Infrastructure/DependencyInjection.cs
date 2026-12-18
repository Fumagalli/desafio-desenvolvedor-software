using Consolidado.Application;
using Consolidado.Domain;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Consolidado.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestrutura(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<ConsolidadoDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("Consolidado"),
                npgsql => npgsql.EnableRetryOnFailure()));
        services.AddScoped<ISaldoRepository, SaldoRepository>();
        services.AddScoped<AplicarLancamentoHandler>();
        services.AddSingleton<ReprocessadorFilaDeErro>();
        services.AddScoped<ReconciliarSaldoHandler>();
        services.AddHttpClient<ILancamentosClient, LancamentosClient>(http =>
        {
            http.BaseAddress = new Uri(configuration["Lancamentos:Url"] ?? "http://localhost:8081");
            http.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddMassTransit(bus =>
        {
            bus.AddConsumer<LancamentoRegistradoConsumer>();
            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(new Uri(configuration.GetConnectionString("RabbitMq")!));
                rabbit.ReceiveEndpoint(Filas.ConsolidadoLancamentoRegistrado, endpoint =>
                {
                    endpoint.UseMessageRetry(retry =>
                    {
                        retry.Ignore<DomainException>();
                        retry.Ignore<PostgresException>(erro => erro.SqlState == PostgresErrorCodes.NumericValueOutOfRange);
                        retry.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(2));
                    });
                    endpoint.ConfigureConsumer<LancamentoRegistradoConsumer>(context);
                });
            });
        });

        return services;
    }

    public static async Task AplicarMigracoesAsync(this IServiceProvider services)
    {
        await using var escopo = services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<ConsolidadoDbContext>().Database.MigrateAsync();
    }
}

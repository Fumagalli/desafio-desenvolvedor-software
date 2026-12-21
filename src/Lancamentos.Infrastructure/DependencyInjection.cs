using System.Data;
using FluxoCaixa.Contracts;
using Lancamentos.Application;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lancamentos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfraestrutura(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<LancamentosDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("Lancamentos"),
                npgsql => npgsql.EnableRetryOnFailure()));

        services.AddMassTransit(bus =>
        {
            bus.AddEntityFrameworkOutbox<LancamentosDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.IsolationLevel = IsolationLevel.ReadCommitted;
                outbox.QueryDelay = TimeSpan.FromMilliseconds(100);
                outbox.UseBusOutbox();
            });

            bus.UsingRabbitMq((_, rabbit) =>
            {
                rabbit.Host(new Uri(configuration.GetConnectionString("RabbitMq")!));
                rabbit.DeployPublishTopology = true;
                rabbit.Publish<LancamentoRegistrado>(publish => publish.BindQueue(
                    publish.Exchange.ExchangeName, Filas.ConsolidadoLancamentoRegistrado));
            });
        });

        services.AddScoped<ILancamentoRepository, LancamentoRepository>();
        services.AddScoped<IChavesIdempotencia, ChavesIdempotencia>();
        services.AddScoped<IPublicadorEventos, PublicadorEventos>();
        services.AddScoped<IUnidadeDeTrabalho>(provider => provider.GetRequiredService<LancamentosDbContext>());
        services.AddScoped<RegistrarLancamentoHandler>();
        services.AddScoped<EstornarLancamentoHandler>();
        services.AddSingleton(TimeProvider.System);
        services.AddHostedService<MetricasDoOutbox>();

        return services;
    }

    public static async Task AplicarMigracoesAsync(this IServiceProvider services)
    {
        await using var escopo = services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<LancamentosDbContext>().Database.MigrateAsync();
    }
}

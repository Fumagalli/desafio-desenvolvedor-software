using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace Lancamentos.Infrastructure;

public sealed class RabbitMqHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var fabrica = new ConnectionFactory { Uri = new Uri(configuration.GetConnectionString("RabbitMq")!) };
            await using var conexao = await fabrica.CreateConnectionAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("RabbitMQ inacessível.", erro);
        }
    }
}

using System.Diagnostics.Metrics;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lancamentos.Infrastructure;

internal sealed class MetricasDoOutbox(
    IServiceScopeFactory escopos,
    TimeProvider relogio,
    ILogger<MetricasDoOutbox> logger) : IHostedService, IDisposable
{
    private static readonly TimeSpan ValidadeDaLeitura = TimeSpan.FromSeconds(1);

    private readonly Meter _meter = new("Lancamentos.Outbox");
    private readonly Lock _trava = new();
    private Leitura? _ultima;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _meter.CreateObservableGauge(
            "outbox_pendentes",
            () => Medir(leitura => leitura.Pendentes),
            description: "Mensagens do outbox ainda não entregues ao broker");
        _meter.CreateObservableGauge(
            "outbox_idade_mais_antiga_segundos",
            () => Medir(leitura => leitura.MaisAntiga is { } envio
                ? (relogio.GetUtcNow().UtcDateTime - envio).TotalSeconds
                : 0d),
            description: "Idade da mensagem pendente mais antiga");

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose() => _meter.Dispose();

    private IEnumerable<Measurement<T>> Medir<T>(Func<Leitura, T> valor) where T : struct =>
        Ler() is { } leitura ? [new Measurement<T>(valor(leitura))] : [];

    private Leitura? Ler()
    {
        lock (_trava)
        {
            if (_ultima is not null && relogio.GetUtcNow() - _ultima.Em < ValidadeDaLeitura)
                return _ultima;

            try
            {
                using var escopo = escopos.CreateScope();
                var agregado = escopo.ServiceProvider.GetRequiredService<LancamentosDbContext>()
                    .Set<OutboxMessage>()
                    .GroupBy(_ => 1)
                    .Select(grupo => new { Pendentes = grupo.LongCount(), MaisAntiga = grupo.Min(x => x.SentTime) })
                    .SingleOrDefault();

                return _ultima = new Leitura(relogio.GetUtcNow(), agregado?.Pendentes ?? 0, agregado?.MaisAntiga);
            }
            catch (Exception erro)
            {
                logger.LogWarning(erro, "Não foi possível ler o outbox para as métricas");
                return _ultima = null;
            }
        }
    }

    private sealed record Leitura(DateTimeOffset Em, long Pendentes, DateTime? MaisAntiga);
}

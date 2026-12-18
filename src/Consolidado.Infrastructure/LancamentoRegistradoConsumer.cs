using Consolidado.Application;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Consolidado.Infrastructure;

internal sealed class LancamentoRegistradoConsumer(
    AplicarLancamentoHandler handler,
    ILogger<LancamentoRegistradoConsumer> logger) : IConsumer<LancamentoRegistrado>
{
    public async Task Consume(ConsumeContext<LancamentoRegistrado> context)
    {
        if (!await handler.ExecutarAsync(context.Message, context.CancellationToken))
            logger.LogInformation("Lançamento {LancamentoId} já consolidado, mensagem ignorada", context.Message.LancamentoId);
    }
}

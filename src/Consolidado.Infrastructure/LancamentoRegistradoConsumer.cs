using Consolidado.Application;
using FluxoCaixa.Contracts;
using MassTransit;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Consolidado.Infrastructure;

internal sealed class LancamentoRegistradoConsumer(
    AplicarLancamentoHandler handler,
    ILogger<LancamentoRegistradoConsumer> logger) : IConsumer<LancamentoRegistrado>
{
    public async Task Consume(ConsumeContext<LancamentoRegistrado> context)
    {
        try
        {
            if (!await handler.ExecutarAsync(context.Message, context.CancellationToken))
                logger.LogInformation("Lançamento {LancamentoId} já consolidado, mensagem ignorada", context.Message.LancamentoId);
        }
        catch (PostgresException erro) when (erro.SqlState == PostgresErrorCodes.NumericValueOutOfRange)
        {
            logger.LogError(
                erro,
                "Lançamento {LancamentoId} excede a capacidade do saldo de {Data}; mensagem segue para a fila de erro",
                context.Message.LancamentoId,
                context.Message.Data);
            throw;
        }
    }
}

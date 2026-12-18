using FluxoCaixa.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Consolidado.Infrastructure;

public sealed class ReprocessadorFilaDeErro(IConfiguration configuration, ILogger<ReprocessadorFilaDeErro> logger)
{
    private const string FilaDeErro = Filas.ConsolidadoLancamentoRegistrado + "_error";

    public async Task<int> ReprocessarAsync(CancellationToken cancellationToken)
    {
        var fabrica = new ConnectionFactory { Uri = new Uri(configuration.GetConnectionString("RabbitMq")!) };
        await using var conexao = await fabrica.CreateConnectionAsync(cancellationToken);
        await using var canal = await conexao.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        uint pendentes;
        try
        {
            pendentes = (await canal.QueueDeclarePassiveAsync(FilaDeErro, cancellationToken)).MessageCount;
        }
        catch (OperationInterruptedException erro) when (erro.ShutdownReason?.ReplyCode == 404)
        {
            return 0;
        }

        var movidas = 0;

        while (movidas < pendentes
               && await canal.BasicGetAsync(FilaDeErro, autoAck: false, cancellationToken) is { } mensagem)
        {
            await canal.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: Filas.ConsolidadoLancamentoRegistrado,
                mandatory: true,
                basicProperties: new BasicProperties(mensagem.BasicProperties),
                body: mensagem.Body,
                cancellationToken: cancellationToken);
            await canal.BasicAckAsync(mensagem.DeliveryTag, multiple: false, cancellationToken);
            movidas++;
        }

        logger.LogInformation("{Quantidade} mensagens devolvidas da fila de erro", movidas);
        return movidas;
    }
}

using Consolidado.Domain;
using FluxoCaixa.Contracts;

namespace Consolidado.Application;

public sealed class AplicarLancamentoHandler(ISaldoRepository repositorio)
{
    public Task<bool> ExecutarAsync(LancamentoRegistrado evento, CancellationToken cancellationToken) =>
        repositorio.AplicarAsync(
            Movimento.Criar(evento.LancamentoId, evento.Data, evento.Tipo, evento.Valor),
            cancellationToken);
}

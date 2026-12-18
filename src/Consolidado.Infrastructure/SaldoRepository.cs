using Consolidado.Application;
using Consolidado.Domain;
using Microsoft.EntityFrameworkCore;

namespace Consolidado.Infrastructure;

internal sealed class SaldoRepository(ConsolidadoDbContext contexto) : ISaldoRepository
{
    public Task<bool> AplicarAsync(Movimento movimento, CancellationToken cancellationToken) =>
        contexto.Database.CreateExecutionStrategy().ExecuteAsync(
            token => AplicarEmTransacaoAsync(movimento, token), cancellationToken);

    private async Task<bool> AplicarEmTransacaoAsync(Movimento movimento, CancellationToken cancellationToken)
    {
        await using var transacao = await contexto.Database.BeginTransactionAsync(cancellationToken);

        var inseridas = await contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO mensagens_processadas (lancamento_id) VALUES ({movimento.LancamentoId}) ON CONFLICT (lancamento_id) DO NOTHING",
            cancellationToken);

        if (inseridas == 0)
            return false;

        await contexto.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO saldo_diario (data, total_creditos, total_debitos)
             VALUES ({movimento.Data}, {movimento.Credito}, {movimento.Debito})
             ON CONFLICT (data) DO UPDATE SET
                 total_creditos = saldo_diario.total_creditos + EXCLUDED.total_creditos,
                 total_debitos = saldo_diario.total_debitos + EXCLUDED.total_debitos
             """,
            cancellationToken);

        await transacao.CommitAsync(cancellationToken);
        return true;
    }

    public Task<SaldoDiario?> ObterAsync(DateOnly data, CancellationToken cancellationToken) =>
        contexto.Saldos.AsNoTracking().SingleOrDefaultAsync(x => x.Data == data, cancellationToken);
}

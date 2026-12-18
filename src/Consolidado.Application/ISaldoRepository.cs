using Consolidado.Domain;

namespace Consolidado.Application;

public interface ISaldoRepository
{
    Task<bool> AplicarAsync(Movimento movimento, CancellationToken cancellationToken);
    Task<SaldoDiario?> ObterAsync(DateOnly data, CancellationToken cancellationToken);
}

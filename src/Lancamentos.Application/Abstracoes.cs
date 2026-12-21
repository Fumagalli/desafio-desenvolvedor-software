using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Application;

public interface ILancamentoRepository
{
    void Adicionar(Lancamento lancamento);
    Task<Lancamento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);
    Task<TotaisDoDia> TotalizarAsync(DateOnly data, CancellationToken cancellationToken);
    Task<Lancamento?> ObterEstornoDeAsync(Guid original, CancellationToken cancellationToken);
    Task<int> ContarPorDataAsync(DateOnly data, CancellationToken cancellationToken);
    Task<IReadOnlyList<Lancamento>> ListarPorDataAsync(DateOnly data, int pagina, int tamanho, CancellationToken cancellationToken);
}

public interface IPublicadorEventos
{
    Task PublicarAsync(LancamentoRegistrado evento, CancellationToken cancellationToken);
}

public interface IChavesIdempotencia
{
    Task<ChaveIdempotencia?> ObterAsync(string chave, CancellationToken cancellationToken);
    void Adicionar(ChaveIdempotencia chave);
}

public interface IUnidadeDeTrabalho
{
    Task SalvarAsync(CancellationToken cancellationToken);
}

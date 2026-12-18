using FluxoCaixa.Contracts;
using Lancamentos.Application;
using Lancamentos.Domain;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Lancamentos.Infrastructure;

internal sealed class LancamentoRepository(LancamentosDbContext contexto) : ILancamentoRepository
{
    public void Adicionar(Lancamento lancamento) => contexto.Lancamentos.Add(lancamento);

    public Task<Lancamento?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken) =>
        contexto.Lancamentos.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Lancamento>> ListarPorDataAsync(DateOnly data, int pagina, int tamanho, CancellationToken cancellationToken) =>
        await contexto.Lancamentos.AsNoTracking()
            .Where(x => x.Data == data)
            .OrderBy(x => x.Id)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .ToListAsync(cancellationToken);
}

internal sealed class ChavesIdempotencia(LancamentosDbContext contexto) : IChavesIdempotencia
{
    public Task<ChaveIdempotencia?> ObterAsync(string chave, CancellationToken cancellationToken) =>
        contexto.ChavesIdempotencia.AsNoTracking().SingleOrDefaultAsync(x => x.Chave == chave, cancellationToken);

    public void Adicionar(ChaveIdempotencia chave) => contexto.ChavesIdempotencia.Add(chave);
}

internal sealed class PublicadorEventos(IPublishEndpoint publishEndpoint) : IPublicadorEventos
{
    public Task PublicarAsync(LancamentoRegistrado evento, CancellationToken cancellationToken) =>
        publishEndpoint.Publish(evento, cancellationToken);
}

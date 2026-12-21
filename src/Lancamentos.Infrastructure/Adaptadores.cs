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

    public async Task<TotaisDoDia> TotalizarAsync(DateOnly data, CancellationToken cancellationToken)
    {
        var porTipo = await contexto.Lancamentos.AsNoTracking()
            .Where(x => x.Data == data)
            .GroupBy(x => x.Tipo)
            .Select(grupo => new { Tipo = grupo.Key, Total = grupo.Sum(x => x.Valor) })
            .ToDictionaryAsync(x => x.Tipo, x => x.Total, cancellationToken);

        return new TotaisDoDia(data, porTipo.GetValueOrDefault(TipoLancamento.Credito), porTipo.GetValueOrDefault(TipoLancamento.Debito));
    }

    public Task<Lancamento?> ObterEstornoDeAsync(Guid original, CancellationToken cancellationToken) =>
        contexto.Lancamentos.AsNoTracking().SingleOrDefaultAsync(x => x.EstornoDe == original, cancellationToken);

    public Task<int> ContarPorDataAsync(DateOnly data, CancellationToken cancellationToken) =>
        contexto.Lancamentos.CountAsync(x => x.Data == data, cancellationToken);

    public async Task<IReadOnlyList<Lancamento>> ListarPorDataAsync(DateOnly data, int pagina, int tamanho, CancellationToken cancellationToken) =>
        await contexto.Lancamentos.AsNoTracking()
            .Where(x => x.Data == data)
            .OrderBy(x => x.Id)
            .Skip((int)Math.Min((pagina - 1L) * tamanho, int.MaxValue))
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

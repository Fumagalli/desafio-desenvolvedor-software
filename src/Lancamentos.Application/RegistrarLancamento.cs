using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Application;

public sealed record RegistrarLancamentoCommand(TipoLancamento Tipo, decimal Valor, DateOnly Data, string? Descricao, string? Chave = null, string? Origem = null);

public sealed class RegistrarLancamentoHandler(
    ILancamentoRepository repositorio,
    IPublicadorEventos publicador,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IChavesIdempotencia chaves,
    TimeProvider relogio)
{
    public async Task<Lancamento> ExecutarAsync(RegistrarLancamentoCommand comando, CancellationToken cancellationToken)
    {
        var lancamento = Lancamento.Registrar(comando.Tipo, comando.Valor, comando.Data, comando.Descricao, AgoraEmMicrossegundos(), comando.Origem);
        var chave = string.IsNullOrWhiteSpace(comando.Chave) ? null : ChaveIdempotencia.Para(comando.Chave, lancamento);

        if (chave is not null && await chaves.ObterAsync(chave.Chave, cancellationToken) is { } anterior)
            return await RepetirAsync(anterior, chave, cancellationToken);

        repositorio.Adicionar(lancamento);
        await publicador.PublicarAsync(
            new LancamentoRegistrado(lancamento.Id, lancamento.Data, lancamento.Tipo, lancamento.Valor, lancamento.CriadoEm, lancamento.Origem),
            cancellationToken);

        if (chave is not null)
            chaves.Adicionar(chave);

        try
        {
            await unidadeDeTrabalho.SalvarAsync(cancellationToken);
        }
        catch (ChaveIdempotenciaDuplicadaException) when (chave is not null)
        {
            return await RepetirAsync((await chaves.ObterAsync(chave.Chave, cancellationToken))!, chave, cancellationToken);
        }

        return lancamento;
    }

    private async Task<Lancamento> RepetirAsync(ChaveIdempotencia anterior, ChaveIdempotencia atual, CancellationToken cancellationToken) =>
        anterior.Impressao == atual.Impressao
            ? (await repositorio.ObterPorIdAsync(anterior.LancamentoId, cancellationToken))!
            : throw new ChaveIdempotenciaDivergenteException();

    private DateTimeOffset AgoraEmMicrossegundos()
    {
        var agora = relogio.GetUtcNow();
        return agora.AddTicks(-(agora.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}

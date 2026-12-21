using FluxoCaixa.Contracts;
using Lancamentos.Domain;

namespace Lancamentos.Application;

public sealed record ResultadoDoEstorno(Lancamento Estorno, bool Criado);

public sealed class LancamentoNaoEncontradoException(Guid id)
    : Exception($"Lançamento {id} não encontrado.");

public sealed class EstornoDuplicadoException(Exception causa)
    : Exception("O lançamento já foi estornado por outra requisição.", causa);

public sealed class EstornarLancamentoHandler(
    ILancamentoRepository repositorio,
    IPublicadorEventos publicador,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider relogio)
{
    public async Task<ResultadoDoEstorno> ExecutarAsync(Guid id, CancellationToken cancellationToken)
    {
        var original = await repositorio.ObterPorIdAsync(id, cancellationToken)
            ?? throw new LancamentoNaoEncontradoException(id);

        var estorno = Lancamento.Estornar(original, AgoraEmMicrossegundos());

        if (await repositorio.ObterEstornoDeAsync(id, cancellationToken) is { } existente)
            return new ResultadoDoEstorno(existente, false);

        repositorio.Adicionar(estorno);
        await publicador.PublicarAsync(
            new LancamentoRegistrado(estorno.Id, estorno.Data, estorno.Tipo, estorno.Valor, estorno.CriadoEm, estorno.Origem),
            cancellationToken);

        try
        {
            await unidadeDeTrabalho.SalvarAsync(cancellationToken);
        }
        catch (EstornoDuplicadoException)
        {
            return new ResultadoDoEstorno((await repositorio.ObterEstornoDeAsync(id, cancellationToken))!, false);
        }

        return new ResultadoDoEstorno(estorno, true);
    }

    private DateTimeOffset AgoraEmMicrossegundos()
    {
        var agora = relogio.GetUtcNow();
        return agora.AddTicks(-(agora.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}

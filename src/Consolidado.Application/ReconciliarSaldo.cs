using System.Text.Json.Serialization;
using Consolidado.Domain;
using FluxoCaixa.Contracts;

namespace Consolidado.Application;

public interface ILancamentosClient
{
    Task<TotaisDoDia> ObterTotaisAsync(DateOnly data, CancellationToken cancellationToken);
}

public sealed class LancamentosIndisponivelException(Exception causa)
    : Exception("Não foi possível obter os totais do serviço de Lançamentos.", causa);

[JsonConverter(typeof(JsonStringEnumConverter<SituacaoReconciliacao>))]
public enum SituacaoReconciliacao
{
    [JsonStringEnumMemberName("ok")]
    Ok,

    [JsonStringEnumMemberName("divergente")]
    Divergente
}

public sealed record Reconciliacao(DateOnly Data, SituacaoReconciliacao Situacao, SaldoDiario Consolidado, SaldoDiario Lancamentos);

public sealed class ReconciliarSaldoHandler(ISaldoRepository repositorio, ILancamentosClient lancamentos)
{
    public async Task<Reconciliacao> ExecutarAsync(DateOnly data, CancellationToken cancellationToken)
    {
        var totais = await lancamentos.ObterTotaisAsync(data, cancellationToken);
        var esperado = new SaldoDiario(data, totais.TotalCreditos, totais.TotalDebitos);
        var consolidado = await repositorio.ObterAsync(data, cancellationToken) ?? SaldoDiario.SemMovimento(data);
        var confere = consolidado.TotalCreditos == esperado.TotalCreditos && consolidado.TotalDebitos == esperado.TotalDebitos;

        return new Reconciliacao(data, confere ? SituacaoReconciliacao.Ok : SituacaoReconciliacao.Divergente, consolidado, esperado);
    }
}

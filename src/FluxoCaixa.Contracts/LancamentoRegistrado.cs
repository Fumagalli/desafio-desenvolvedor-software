namespace FluxoCaixa.Contracts;

public static class Filas
{
    public const string ConsolidadoLancamentoRegistrado = "consolidado-lancamento-registrado";
}

public sealed record LancamentoRegistrado(
    Guid LancamentoId,
    DateOnly Data,
    string Tipo,
    decimal Valor,
    DateTimeOffset RegistradoEm);

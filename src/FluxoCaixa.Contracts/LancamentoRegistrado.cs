namespace FluxoCaixa.Contracts;

public sealed record LancamentoRegistrado(
    Guid LancamentoId,
    DateOnly Data,
    string Tipo,
    decimal Valor,
    DateTimeOffset RegistradoEm);

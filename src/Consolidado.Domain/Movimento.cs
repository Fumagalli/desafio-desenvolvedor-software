using FluxoCaixa.Contracts;
namespace Consolidado.Domain;

public sealed record Movimento
{
    private Movimento(Guid lancamentoId, DateOnly data, decimal credito, decimal debito)
    {
        LancamentoId = lancamentoId;
        Data = data;
        Credito = credito;
        Debito = debito;
    }

    public Guid LancamentoId { get; }
    public DateOnly Data { get; }
    public decimal Credito { get; }
    public decimal Debito { get; }

    public static Movimento Criar(Guid lancamentoId, DateOnly data, TipoLancamento tipo, decimal valor)
    {
        if (valor <= 0)
            throw new ArgumentOutOfRangeException(nameof(valor), valor, "Valor deve ser positivo.");

        return tipo switch
        {
            TipoLancamento.Credito => new Movimento(lancamentoId, data, valor, 0m),
            TipoLancamento.Debito => new Movimento(lancamentoId, data, 0m, valor),
            _ => throw new ArgumentException($"Tipo de lançamento desconhecido: {tipo}.", nameof(tipo))
        };
    }
}

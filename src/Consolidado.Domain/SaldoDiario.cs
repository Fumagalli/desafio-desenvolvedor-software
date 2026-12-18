namespace Consolidado.Domain;

public sealed class SaldoDiario(DateOnly data, decimal totalCreditos, decimal totalDebitos)
{
    public DateOnly Data { get; } = data;
    public decimal TotalCreditos { get; } = totalCreditos;
    public decimal TotalDebitos { get; } = totalDebitos;
    public decimal Saldo => TotalCreditos - TotalDebitos;

    public static SaldoDiario SemMovimento(DateOnly data) => new(data, 0m, 0m);
}

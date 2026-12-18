using System.Net;

namespace Painel.Servicos;

public sealed class NovoLancamento
{
    public string Tipo { get; set; } = "Credito";
    public decimal? Valor { get; set; }
    public DateOnly Data { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public string? Descricao { get; set; }
}

public sealed record Lancamento(Guid Id, string Tipo, decimal Valor, DateOnly Data, string? Descricao, DateTimeOffset CriadoEm);

public sealed record SaldoDiario(DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal Saldo);

public sealed record Resultado<T>(T? Valor, IReadOnlyList<string> Erros)
{
    public HttpStatusCode? Status { get; init; }

    public bool Sucesso => Erros.Count == 0;

    public static Resultado<T> Ok(T valor) => new(valor, []);

    public static Resultado<T> Falha(params IReadOnlyList<string> erros) => new(default, erros);
}

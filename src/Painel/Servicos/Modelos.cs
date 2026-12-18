using System.Net;

namespace Painel.Servicos;

public sealed class NovoLancamento(TimeProvider? relogio = null)
{
    private readonly TimeProvider _relogio = relogio ?? TimeProvider.System;
    private DateOnly? _dataEscolhida;
    private DateOnly? _dataFixada;

    public string Tipo { get; set; } = "Credito";
    public decimal? Valor { get; set; }
    public DateOnly Data
    {
        get => _dataEscolhida ?? _dataFixada ?? DateOnly.FromDateTime(_relogio.GetLocalNow().DateTime);
        set => _dataEscolhida = value;
    }

    public string? Descricao { get; set; }
    public string Origem => "painel";

    public void FixarData(DateOnly data) => _dataFixada = data;

    public NovoLancamento Proximo() => new(_relogio) { _dataEscolhida = _dataEscolhida };
}

public sealed record Lancamento(Guid Id, string Tipo, decimal Valor, DateOnly Data, string? Descricao, DateTimeOffset CriadoEm);

public sealed record PaginaDeLancamentos(IReadOnlyList<Lancamento> Itens, int Total)
{
    public const int Tamanho = 50;
}

public sealed record SaldoDiario(DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal Saldo);

public sealed record Resultado<T>(T? Valor, IReadOnlyList<string> Erros)
{
    public HttpStatusCode? Status { get; init; }

    public bool Sucesso => Erros.Count == 0;

    public static Resultado<T> Ok(T valor) => new(valor, []);

    public static Resultado<T> Falha(params IReadOnlyList<string> erros) => new(default, erros);
}

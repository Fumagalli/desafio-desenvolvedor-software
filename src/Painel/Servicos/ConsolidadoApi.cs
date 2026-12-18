namespace Painel.Servicos;

public sealed class ConsolidadoApi(HttpClient http)
{
    private const string Base = "api/consolidado";

    public Task<Resultado<SaldoDiario>> ObterSaldoAsync(DateOnly data) =>
        ApiHttp.EnviarAsync<SaldoDiario>(() => http.GetAsync($"{Base}/saldos/{data:yyyy-MM-dd}"));

    public Task<bool> EstaNoArAsync() => ApiHttp.EstaNoArAsync(http, $"{Base}/health");
}

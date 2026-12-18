namespace Painel.Servicos;

public sealed class AutoscalerApi(HttpClient http)
{
    public Task<Resultado<StatusAutoscaler>> ObterStatusAsync() =>
        ApiHttp.EnviarAsync<StatusAutoscaler>(() => http.GetAsync("api/autoscaler/status"));
}

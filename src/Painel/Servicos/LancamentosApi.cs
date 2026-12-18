using System.Net.Http.Json;

namespace Painel.Servicos;

public sealed class LancamentosApi(HttpClient http)
{
    private const string Base = "api/lancamentos";

    public Task<Resultado<Lancamento>> RegistrarAsync(NovoLancamento novo, string chave) =>
        ApiHttp.EnviarAsync<Lancamento>(async () =>
        {
            using var requisicao = new HttpRequestMessage(HttpMethod.Post, $"{Base}/lancamentos")
            {
                Content = JsonContent.Create(novo)
            };
            requisicao.Headers.Add("Idempotency-Key", chave);
            return await http.SendAsync(requisicao);
        });

    public Task<Resultado<IReadOnlyList<Lancamento>>> ListarAsync(DateOnly data) =>
        ApiHttp.EnviarAsync<IReadOnlyList<Lancamento>>(() =>
            http.GetAsync($"{Base}/lancamentos?data={data:yyyy-MM-dd}&tamanho=200"));

    public Task<bool> EstaNoArAsync() => ApiHttp.EstaNoArAsync(http, $"{Base}/health");
}

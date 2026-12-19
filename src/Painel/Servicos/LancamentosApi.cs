using System.Globalization;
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

    public async Task<Resultado<PaginaDeLancamentos>> ListarAsync(DateOnly data, int pagina = 1)
    {
        int? total = null;
        var resultado = await ApiHttp.EnviarAsync<IReadOnlyList<Lancamento>>(async () =>
        {
            var resposta = await http.GetAsync(
                $"{Base}/lancamentos?data={data:yyyy-MM-dd}&pagina={pagina}&tamanho={PaginaDeLancamentos.Tamanho}");

            if (resposta.Headers.TryGetValues("X-Total-Count", out var valores) && int.TryParse(valores.First(), NumberStyles.None, CultureInfo.InvariantCulture, out var lido))
                total = lido;

            return resposta;
        });

        return resultado.Valor is { } itens
            ? Resultado<PaginaDeLancamentos>.Ok(new(itens, total ?? itens.Count))
            : Resultado<PaginaDeLancamentos>.Falha(resultado.Erros) with { Status = resultado.Status };
    }

    public Task<bool> EstaNoArAsync() => ApiHttp.EstaNoArAsync(http, $"{Base}/health");
}

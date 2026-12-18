using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Painel.Servicos;

internal static class ApiHttp
{
    public static async Task<Resultado<T>> EnviarAsync<T>(Func<Task<HttpResponseMessage>> requisicao)
    {
        try
        {
            using var resposta = await requisicao();

            if (!resposta.IsSuccessStatusCode)
                return Resultado<T>.Falha(resposta.StatusCode == HttpStatusCode.UnprocessableEntity
                    ? ["Este envio já foi registrado com outros dados. Confira a lista antes de enviar de novo."]
                    : await LerErrosAsync(resposta)) with { Status = resposta.StatusCode };

            return await resposta.Content.ReadFromJsonAsync<T>() is { } valor
                ? Resultado<T>.Ok(valor)
                : Resultado<T>.Falha("Resposta vazia do servidor.");
        }
        catch (TaskCanceledException)
        {
            return Resultado<T>.Falha("O servidor demorou demais para responder. Reenvie sem alterar o formulário: o lançamento não será duplicado.");
        }
        catch (Exception erro) when (erro is HttpRequestException or JsonException)
        {
            return Resultado<T>.Falha("Não foi possível falar com o servidor.");
        }
    }

    public static async Task<bool> EstaNoArAsync(HttpClient http, string caminho)
    {
        try
        {
            using var resposta = await http.GetAsync(caminho);
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static async Task<IReadOnlyList<string>> LerErrosAsync(HttpResponseMessage resposta)
    {
        try
        {
            var problema = await resposta.Content.ReadFromJsonAsync<Problema>();
            var erros = problema?.Errors?.SelectMany(campo => campo.Value).ToList() ?? [];

            if (erros.Count > 0)
                return erros;

            if ((problema?.Detail ?? problema?.Title) is { } mensagem)
                return [mensagem];
        }
        catch (Exception erro) when (erro is JsonException or NotSupportedException)
        {
            return [$"Falha no servidor (HTTP {(int)resposta.StatusCode})."];
        }

        return [$"Falha no servidor (HTTP {(int)resposta.StatusCode})."];
    }

    private sealed record Problema(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
}

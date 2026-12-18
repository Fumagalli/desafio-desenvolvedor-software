using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;

namespace Consolidado.Api;

internal sealed partial class EntradaInvalidaHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException erro)
            return false;

        var resultado = erro.StatusCode == StatusCodes.Status400BadRequest
            ? Results.ValidationProblem(Descrever(erro))
            : Results.Problem(statusCode: erro.StatusCode);
        await resultado.ExecuteAsync(httpContext);
        return true;
    }

    private static Dictionary<string, string[]> Descrever(BadHttpRequestException erro)
    {
        if (erro.InnerException is JsonException json)
        {
            var caminho = json.Path?.TrimStart('$').TrimStart('.');
            return string.IsNullOrEmpty(caminho)
                ? Erro("corpo", "O corpo não é um JSON válido.")
                : Erro(caminho, "Valor com tipo ou formato inválido.");
        }

        var parametro = Parametro().Match(erro.Message);

        if (!parametro.Success || erro.Message.Contains("from body", StringComparison.Ordinal))
            return Erro("corpo", "O corpo da requisição é obrigatório e deve ser um JSON.");

        var motivo = erro.Message.StartsWith("Required", StringComparison.Ordinal)
            ? "Parâmetro obrigatório ausente."
            : parametro.Groups["tipo"].Value == nameof(DateOnly)
                ? "Data inválida. Use o formato yyyy-MM-dd."
                : "Valor com formato inválido.";
        return Erro(parametro.Groups["nome"].Value, motivo);
    }

    private static Dictionary<string, string[]> Erro(string campo, string motivo) => new() { [campo] = [motivo] };

    [GeneratedRegex("\"(?<tipo>\\w+)\\?? (?<nome>\\w+)\"")]
    private static partial Regex Parametro();
}

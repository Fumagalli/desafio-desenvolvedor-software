using System.Net.Http.Json;
using System.Text.Json;
using Consolidado.Application;
using FluxoCaixa.Contracts;

namespace Consolidado.Infrastructure;

internal sealed class LancamentosClient(HttpClient http) : ILancamentosClient
{
    public async Task<TotaisDoDia> ObterTotaisAsync(DateOnly data, CancellationToken cancellationToken)
    {
        try
        {
            return (await http.GetFromJsonAsync<TotaisDoDia>($"lancamentos/totais?data={data:yyyy-MM-dd}", cancellationToken))!;
        }
        catch (Exception erro) when (erro is HttpRequestException or JsonException
            || (erro is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new LancamentosIndisponivelException(erro);
        }
    }
}

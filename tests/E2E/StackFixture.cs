namespace E2E;

public sealed class StackFixture : IAsyncLifetime
{
    private const string Fila = "consolidado-lancamento-registrado";

    public HttpClient Lancamentos { get; private set; } = null!;
    public HttpClient Consolidado { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        try
        {
            await Compose.ExecutarAsync("up", "-d", "--build");
            Lancamentos = await CriarClienteAsync("lancamentos-api");
            Consolidado = await CriarClienteAsync("consolidado-gateway");

            await Espera.AteAsync("lançamentos no ar", () => RespondeAsync(Lancamentos));
            await AguardarConsolidadoAsync();
        }
        catch
        {
            await DerrubarAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        Lancamentos?.Dispose();
        Consolidado?.Dispose();
        await DerrubarAsync();
    }

    public async Task AguardarConsolidadoAsync()
    {
        await Espera.AteAsync("consolidado no ar", () => RespondeAsync(Consolidado));
        await Espera.AteAsync("consumidor ligado à fila", TemConsumidorAsync);
    }

    private static Task<string> DerrubarAsync() => Compose.ExecutarAsync("down", "-v", "--remove-orphans", "--rmi", "local");

    private static async Task<HttpClient> CriarClienteAsync(string servico)
    {
        var endereco = (await Compose.ExecutarAsync("port", servico, "8080")).Trim();
        return new HttpClient { BaseAddress = new Uri($"http://{endereco}/"), Timeout = TimeSpan.FromSeconds(10) };
    }

    private static async Task<bool> RespondeAsync(HttpClient cliente)
    {
        try
        {
            using var resposta = await cliente.GetAsync("health");
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception erro) when (erro is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static async Task<bool> TemConsumidorAsync()
    {
        var filas = await Compose.ExecutarAsync("exec", "-T", "rabbitmq", "rabbitmqctl", "-q", "list_queues", "name", "consumers", "--no-table-headers");
        return filas.Split('\n').Any(linha =>
            linha.Trim().Split('\t') is [Fila, var consumidores] && consumidores != "0");
    }
}

namespace E2E;

internal static class Espera
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(1);

    public static async Task AteAsync(string condicao, Func<Task<bool>> pronta)
    {
        var fim = DateTime.UtcNow + Limite;

        while (!await pronta())
        {
            if (DateTime.UtcNow > fim)
                throw new TimeoutException($"Tempo esgotado esperando: {condicao}.");

            await Task.Delay(Intervalo);
        }
    }
}

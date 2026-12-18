using System.Diagnostics;

namespace E2E;

internal static class Compose
{
    private static readonly string Projeto = $"fluxocaixa-e2e-{Guid.NewGuid().ToString("N")[..8]}";
    private static readonly TimeSpan Limite = TimeSpan.FromMinutes(15);
    private static readonly string Raiz = LocalizarRaiz();

    public static async Task<string> ExecutarAsync(params string[] argumentos)
    {
        var inicio = new ProcessStartInfo("docker")
        {
            WorkingDirectory = Raiz,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var argumento in (string[])["compose", "-p", Projeto, "-f", "docker-compose.yml", "-f", "tests/E2E/docker-compose.e2e.yml", .. argumentos])
            inicio.ArgumentList.Add(argumento);

        using var processo = Process.Start(inicio) ?? throw new InvalidOperationException("Não foi possível executar o docker.");
        using var prazo = new CancellationTokenSource(Limite);
        var saida = processo.StandardOutput.ReadToEndAsync(prazo.Token);
        var erro = processo.StandardError.ReadToEndAsync(prazo.Token);

        try
        {
            await processo.WaitForExitAsync(prazo.Token);
        }
        catch (OperationCanceledException)
        {
            processo.Kill(entireProcessTree: true);
            throw;
        }

        return processo.ExitCode == 0
            ? await saida
            : throw new InvalidOperationException($"docker compose {string.Join(' ', argumentos)} saiu com {processo.ExitCode}: {await erro}");
    }

    private static string LocalizarRaiz()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);

        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "FluxoCaixa.slnx")))
            pasta = pasta.Parent;

        return pasta?.FullName ?? throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}

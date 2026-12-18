using System.Net;
using System.Net.Sockets;

namespace Consolidado.Api;

public interface IResolvedorDeNomes
{
    Task<IPAddress[]> ResolverAsync(string nome, CancellationToken cancellationToken);
}

internal sealed class ResolvedorDns : IResolvedorDeNomes
{
    public Task<IPAddress[]> ResolverAsync(string nome, CancellationToken cancellationToken) =>
        Dns.GetHostAddressesAsync(nome, cancellationToken);
}

public sealed class ProxiesConhecidos(
    IConfiguration configuration,
    IResolvedorDeNomes resolvedor,
    ILogger<ProxiesConhecidos> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(10);

    private volatile HashSet<IPAddress> _enderecos = [];

    public bool Confia(IPAddress endereco) => _enderecos.Contains(Normalizar(endereco));

    public async Task AtualizarAsync(CancellationToken cancellationToken)
    {
        var encontrados = new HashSet<IPAddress>();
        var nomes = configuration["Proxies:Nomes"]?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];

        foreach (var nome in nomes)
        {
            try
            {
                encontrados.UnionWith((await resolvedor.ResolverAsync(nome, cancellationToken)).Select(Normalizar));
            }
            catch (SocketException erro)
            {
                logger.LogDebug(erro, "Proxy {Proxy} não resolvido; o X-Forwarded-For dele não será aceito", nome);
            }
            catch (Exception erro) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(erro, "Falha ao resolver o proxy {Proxy}; o X-Forwarded-For dele não será aceito", nome);
            }
        }

        _enderecos = encontrados;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await AtualizarAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var relogio = new PeriodicTimer(Intervalo);

        while (await relogio.WaitForNextTickAsync(stoppingToken))
            await AtualizarAsync(stoppingToken);
    }

    private static IPAddress Normalizar(IPAddress endereco) =>
        endereco.IsIPv4MappedToIPv6 ? endereco.MapToIPv4() : endereco;
}

internal static class ProxiesConfiaveis
{
    public static void AddProxiesConfiaveis(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IResolvedorDeNomes, ResolvedorDns>();
        builder.Services.AddSingleton<ProxiesConhecidos>();
        builder.Services.AddHostedService(servicos => servicos.GetRequiredService<ProxiesConhecidos>());
    }

    public static void UseProxiesConfiaveis(this WebApplication app)
    {
        var proxies = app.Services.GetRequiredService<ProxiesConhecidos>();

        app.Use((contexto, proximo) =>
        {
            var ultimoSalto = contexto.Request.Headers["X-Forwarded-For"].ToString().Split(',')[^1].Trim();

            if (contexto.Connection.RemoteIpAddress is { } origem && proxies.Confia(origem)
                && IPAddress.TryParse(ultimoSalto, out var cliente))
                contexto.Connection.RemoteIpAddress = cliente;

            return proximo(contexto);
        });
    }
}

using Microsoft.AspNetCore.HttpOverrides;

namespace Consolidado.Api;

internal static class ProxiesConfiaveis
{
    public static void AddProxiesConfiaveis(this WebApplicationBuilder builder) =>
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardLimit = 1;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(builder.Configuration["Proxies:RedeConfiavel"] ?? "172.16.0.0/12"));
        });
}

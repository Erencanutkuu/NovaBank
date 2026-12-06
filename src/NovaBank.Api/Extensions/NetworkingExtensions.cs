using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace NovaBank.Api.Extensions;

public static class NetworkingExtensions
{
    // Reverse proxy arkasında X-Forwarded-For / X-Forwarded-Proto başlıklarını yalnızca açıkça güvenilen proxy'lerden kabul eder.
    public static IServiceCollection AddApiForwardedHeaders(
        this IServiceCollection services, IConfiguration configuration)
    {
        var proxies = configuration.GetSection("Networking:KnownProxies").Get<string[]>() ?? [];
        var networks = configuration.GetSection("Networking:KnownNetworks").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            if (proxies.Length == 0 && networks.Length == 0)
            {
                return;
            }

            options.KnownProxies.Clear();
            options.KnownNetworks.Clear();

            foreach (var proxy in proxies)
            {
                if (!IPAddress.TryParse(proxy, out var ip))
                {
                    throw new InvalidOperationException($"Geçersiz Networking:KnownProxies adresi: '{proxy}'.");
                }

                options.KnownProxies.Add(ip);
            }

            foreach (var network in networks)
            {
                var parts = network.Split('/', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var prefix) || !int.TryParse(parts[1], out var length))
                {
                    throw new InvalidOperationException($"Geçersiz Networking:KnownNetworks CIDR değeri: '{network}'.");
                }

                options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, length));
            }
        });

        return services;
    }
}

using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PulseForms.Infrastructure;

public static class ProxyDefaults
{
    public static void AddProxyHeaders(this WebApplicationBuilder builder) => builder.Services.Configure<ForwardedHeadersOptions>(
        options => Configure(options, builder.Configuration["ReverseProxy:KnownNetworks"]));

    public static void Configure(ForwardedHeadersOptions options, string? networks)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        foreach (var value in (networks ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!System.Net.IPNetwork.TryParse(value, out var network)) throw new InvalidOperationException("Invalid ReverseProxy__KnownNetworks CIDR.");
            options.KnownIPNetworks.Add(network);
        }
    }
}

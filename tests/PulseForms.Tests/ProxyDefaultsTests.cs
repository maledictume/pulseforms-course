using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PulseForms.Infrastructure;

namespace PulseForms.Tests;

public sealed class ProxyDefaultsTests
{
    [Theory]
    [InlineData("172.18.0.2", "203.0.113.4", "https")]
    [InlineData("198.51.100.4", "198.51.100.4", "http")]
    public async Task Only_a_known_proxy_can_supply_client_ip_and_scheme(string remote, string expectedIp, string expectedScheme)
    {
        var options = new ForwardedHeadersOptions(); ProxyDefaults.Configure(options, "172.16.0.0/12");
        var context = new DefaultHttpContext(); context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        context.Request.Scheme = "http"; context.Request.Headers["X-Forwarded-For"] = "203.0.113.4"; context.Request.Headers["X-Forwarded-Proto"] = "https";
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(options));
        await middleware.Invoke(context);
        Assert.Equal(expectedIp, context.Connection.RemoteIpAddress!.ToString()); Assert.Equal(expectedScheme, context.Request.Scheme);
    }

    [Fact]
    public void Invalid_network_configuration_is_rejected() => Assert.Throws<InvalidOperationException>(() => ProxyDefaults.Configure(new ForwardedHeadersOptions(), "all-proxies"));
}

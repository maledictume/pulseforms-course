using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PulseForms.Infrastructure;

namespace PulseForms.Tests;

public sealed class ReadinessTests
{
    [Fact]
    public async Task Degraded_dependency_stops_readiness_without_restarting_a_live_process()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = new string('k', 64) });
        builder.AddDefaults("pulseforms-readiness-test");
        builder.Services.AddHealthChecks().AddCheck("unavailable-dependency", () => HealthCheckResult.Degraded());
        await using var app = builder.Build();
        app.UseDefaults();
        await app.StartAsync();
        using var client = app.GetTestClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }
}

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Claims;
using System.Text;
using MassTransit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using PulseForms.Domain;
using Serilog;
using LogContext = Serilog.Context.LogContext;
using Serilog.Formatting.Compact;

namespace PulseForms.Infrastructure;

public static class ObservabilityDefaults
{
    public static void AddObservability(this WebApplicationBuilder builder, string name)
    {
        builder.Host.UseSerilog((_, log) => log.MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
            .Enrich.FromLogContext().Enrich.WithProperty("service", name)
            .WriteTo.Console(new RenderedCompactJsonFormatter()));
        builder.Services.AddProblemDetails();
        builder.Services.AddHealthChecks().AddCheck("live", () => HealthCheckResult.Healthy(), ["live"]);
        builder.Services.AddOpenTelemetry().ConfigureResource(r => r.AddService(name))
            .WithTracing(t => t.AddAspNetCoreInstrumentation(o => o.Filter = c => !c.Request.Path.StartsWithSegments("/health") && c.Request.Path != "/metrics")
                .AddHttpClientInstrumentation().AddSource("MassTransit", "Npgsql", "PulseForms").AddOtlpExporter())
            .WithMetrics(m => m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddRuntimeInstrumentation()
                .AddMeter("PulseForms", "MassTransit", "Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel")
                .AddPrometheusExporter());
    }
}

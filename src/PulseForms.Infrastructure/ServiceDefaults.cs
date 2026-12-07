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

public static class ServiceDefaults
{
    public static void AddDefaults(this WebApplicationBuilder builder, string name)
    {
        builder.AddProxyHeaders(); builder.AddObservability(name); builder.AddAuthenticationDefaults(); builder.Services.AddSingleton(TimeProvider.System);
    }
    public static void UseDefaults(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseSerilogRequestLogging(o => o.EnrichDiagnosticContext = (diagnostic, http) =>
        {
            diagnostic.Set("correlationId", http.Response.Headers["X-Correlation-ID"].ToString());
            diagnostic.Set("traceId", Activity.Current?.TraceId.ToString());
        });
        app.UseMiddleware<RequestPolicyMiddleware>(); app.UseAuthentication(); app.UseAuthorization();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = r => r.Tags.Contains("live") });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = r => !r.Tags.Contains("live"),
            ResultStatusCodes = { [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable }
        });
        app.MapPrometheusScrapingEndpoint("/metrics");
    }
    public static Guid UserId(this ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue("sub"), out var id)
        ? id : throw new DomainException("Войдите в аккаунт.", 401);
}


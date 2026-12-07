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

public static class DatabaseDefaults
{
    public static void AddDatabase<T>(this WebApplicationBuilder builder, string schema) where T : DbContext
    {
        var connection = builder.Configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("ConnectionStrings__Database is required.");
        builder.Services.AddDbContext<T>(o => o.UseNpgsql(connection, p => p.MigrationsHistoryTable("__EFMigrationsHistory", schema)));
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealth<T>>("database", tags: ["ready"]);
    }
    public static async Task InitializeDatabase<T>(this WebApplication app) where T : DbContext
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<T>();
        if (app.Environment.IsEnvironment("Testing")) await db.Database.EnsureCreatedAsync();
        else if (app.Configuration.GetValue<bool>("Database:ApplyMigrations")) await db.Database.MigrateAsync();
    }
}
internal sealed class DatabaseHealth<T>(IServiceScopeFactory scopes) : IHealthCheck where T : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<T>().Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Database unavailable");
    }
}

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

public static class MessagingDefaults
{
    public static void AddMessaging<T>(this WebApplicationBuilder builder, Action<IBusRegistrationConfigurator> consumers) where T : DbContext
    {
        builder.Services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            consumers(x);
            if (builder.Environment.IsEnvironment("Testing"))
            {
                x.UsingInMemory((context, cfg) => cfg.ConfigureEndpoints(context));
                return;
            }
            x.AddEntityFrameworkOutbox<T>(o =>
            {
                // Different service DbContexts can coexist in integration hosts; never cache another model's schema.
                o.UsePostgres(false);
                o.IsolationLevel = System.Data.IsolationLevel.ReadCommitted;
                o.UseBusOutbox();
                o.QueryDelay = TimeSpan.FromSeconds(1);
            });
            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                cfg.UseConsumeFilter(typeof(CorrelationFilter<>), context);
                cfg.UseMessageRetry(r => r.Intervals(500, 2000, 5000));
                if (!name.StartsWith("live-", StringComparison.Ordinal)) cfg.UseEntityFrameworkOutbox<T>(context);
                cfg.PrefetchCount = 16;
            });
            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(builder.Configuration["RabbitMq:Host"] ?? "localhost", builder.Configuration.GetValue<ushort>("RabbitMq:Port", 5672), builder.Configuration["RabbitMq:VirtualHost"] ?? "/", h =>
                {
                    h.Username(builder.Configuration["RabbitMq:Username"] ?? throw new InvalidOperationException("RabbitMq__Username is required."));
                    h.Password(builder.Configuration["RabbitMq:Password"] ?? throw new InvalidOperationException("RabbitMq__Password is required."));
                });
                cfg.UsePublishFilter(typeof(CorrelationPublishFilter<>), context);
                cfg.ConfigureEndpoints(context);
            });
        });
        builder.Services.Configure<MassTransitHostOptions>(o => { o.WaitUntilStarted = true; o.StartTimeout = TimeSpan.FromSeconds(60); o.StopTimeout = TimeSpan.FromSeconds(30); });
    }
}

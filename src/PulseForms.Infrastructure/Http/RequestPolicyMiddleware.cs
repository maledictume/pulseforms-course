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

public sealed class RequestPolicyMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<RequestPolicyMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext c)
    {
        var correlation = OperationContext.Normalize(c.Request.Headers[OperationContext.Header].FirstOrDefault());
        c.Response.Headers[OperationContext.Header] = correlation;
        c.Response.Headers["X-Trace-ID"] = Activity.Current?.TraceId.ToString();
        c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        using var operation = OperationContext.Begin(correlation);
        try
        {
            // Cookie-authenticated mutations must originate from our configured website.
            var origin = c.Request.Headers.Origin.FirstOrDefault();
            var expectedOrigin = configuration["PublicOrigin"]?.TrimEnd('/');
            if (HttpMethods.IsPost(c.Request.Method) || HttpMethods.IsPut(c.Request.Method) || HttpMethods.IsDelete(c.Request.Method) || HttpMethods.IsPatch(c.Request.Method))
            {
                if (!string.IsNullOrEmpty(origin) && !string.Equals(origin.TrimEnd('/'), expectedOrigin, StringComparison.OrdinalIgnoreCase))
                    throw new DomainException("Запрос с этого сайта запрещён.", 403);
            }
            await next(c);
        }
        catch (Exception e) when (!c.Response.HasStarted && e is not OperationCanceledException)
        {
            var status = e switch
            {
                DomainException d => d.Status,
                DbUpdateConcurrencyException => 409,
                DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } => 409,
                BadHttpRequestException => 400,
                _ => 500
            };
            if (status == 500) logger.LogError(e, "Request failed");
            c.Response.Clear();
            c.Response.Headers["X-Correlation-ID"] = correlation;
            await Results.Problem(statusCode: status, title: status == 500 ? "Внутренняя ошибка. Попробуйте позже." :
                e is DomainException ? e.Message : status == 409 ? "Данные уже изменились или ответ уже отправлен." : "Проверьте формат запроса.",
                extensions: new Dictionary<string, object?> { ["traceId"] = Activity.Current?.TraceId.ToString() }).ExecuteAsync(c);
        }
    }
}

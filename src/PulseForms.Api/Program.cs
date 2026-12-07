using System.Threading.RateLimiting;
using MassTransit;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using PulseForms.Api;
using PulseForms.Domain;
using PulseForms.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddDefaults("pulseforms-api");
if (string.IsNullOrWhiteSpace(builder.Configuration["Privacy:Key"]) || builder.Configuration["Privacy:Key"]!.Length < 32)
    throw new InvalidOperationException("Privacy__Key must contain at least 32 random characters.");
builder.AddDatabase<ApiDb>("api");
builder.AddMessaging<ApiDb>(x => x.AddConsumer<CloseSurveyConsumer>());
builder.Services.AddOpenApi();
builder.Services.AddApiApplication();
builder.Services.AddHostedService<UploadCleanup>();
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 6 * 1024 * 1024);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 6 * 1024 * 1024);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    foreach (var (name, permits) in new[] { ("auth", builder.Configuration.GetValue("RateLimits:AuthPerMinute", 15)), ("submit", 30), ("upload", 20) })
        o.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.UseDefaults();
app.UseRateLimiter();
app.MapOpenApi();
app.MapControllers();
await app.InitializeDatabase<ApiDb>();
await app.Initialize();
app.Run();

public partial class Program;

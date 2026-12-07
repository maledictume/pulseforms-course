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

public static class Telemetry
{
    public static readonly ActivitySource Activity = new("PulseForms");
    public static readonly Meter Meter = new("PulseForms");
    public static readonly Counter<long> Votes = Meter.CreateCounter<long>("survey.responses.accepted");
    public static readonly Histogram<double> JobDuration = Meter.CreateHistogram<double>("job.duration", "s");
    public static readonly Counter<long> JobErrors = Meter.CreateCounter<long>("job.errors");
}

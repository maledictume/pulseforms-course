using System.Diagnostics;
using Serilog.Context;
namespace PulseForms.Infrastructure;

public static class OperationContext
{
    public const string Header = "X-Correlation-ID";
    private static readonly AsyncLocal<string?> CurrentValue = new();
    public static string? Current => CurrentValue.Value;
    public static string Normalize(string? value) => !string.IsNullOrEmpty(value) && value.Length <= 64 && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
        ? value : Guid.NewGuid().ToString("N");
    public static IDisposable Begin(string? value = null) => new OperationScope(Normalize(value));
    private sealed class OperationScope : IDisposable
    {
        private readonly string? _previous;
        private readonly IDisposable _correlation;
        private readonly IDisposable _trace;
        public OperationScope(string value)
        {
            _previous = CurrentValue.Value; CurrentValue.Value = value;
            _correlation = LogContext.PushProperty("correlationId", value);
            _trace = LogContext.PushProperty("traceId", Activity.Current?.TraceId.ToString());
        }
        public void Dispose() { _trace.Dispose(); _correlation.Dispose(); CurrentValue.Value = _previous; }
    }
}

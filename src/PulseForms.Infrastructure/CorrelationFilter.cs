using System.Diagnostics;
using MassTransit;
using Serilog.Context;
using PulseForms.Domain;

namespace PulseForms.Infrastructure;

public sealed class CorrelationFilter<T> : IFilter<ConsumeContext<T>> where T : class
{
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        var id = context.Headers.Get<string>(OperationContext.Header) ?? (context.Message as ICorrelatedOperation)?.OperationId
            ?? (context.CorrelationId ?? context.ConversationId ?? context.MessageId)?.ToString("N");
        using var operation = OperationContext.Begin(id);
        await next.Send(context);
    }
    public void Probe(ProbeContext context) => context.CreateFilterScope("correlationLogging");
}

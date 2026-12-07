using MassTransit;
using PulseForms.Domain;
namespace PulseForms.Infrastructure;

public sealed class CorrelationPublishFilter<T> : IFilter<PublishContext<T>> where T : class
{
    public Task Send(PublishContext<T> context, IPipe<PublishContext<T>> next)
    {
        var id = (context.Message as ICorrelatedOperation)?.OperationId ?? OperationContext.Current;
        context.Headers.Set(OperationContext.Header, OperationContext.Normalize(id));
        return next.Send(context);
    }
    public void Probe(ProbeContext context) => context.CreateFilterScope("publishCorrelation");
}

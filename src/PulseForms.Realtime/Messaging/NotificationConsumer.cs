using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Realtime;

public sealed class NotificationConsumer(RealtimeDb db, TimeProvider clock) : IConsumer<NotificationReady>
{
    public async Task Consume(ConsumeContext<NotificationReady> context)
    {
        var e = context.Message;
        if (await db.Notifications.AnyAsync(n => n.Id == e.EventId, context.CancellationToken)) return;
        db.Notifications.Add(new Notification
        {
            Id = e.EventId,
            UserId = e.UserId,
            SurveyId = e.SurveyId,
            Title = e.Title,
            Message = e.Message,
            Kind = e.Kind,
            ResponseCount = e.ResponseCount,
            CreatedAt = e.CreatedAt
        });
        db.Deliveries.Add(new NotificationDelivery { Id = e.EventId, CorrelationId = OperationContext.Current, DueAt = clock.GetUtcNow(), TraceParent = System.Diagnostics.Activity.Current?.Id });
        await db.SaveChangesAsync(context.CancellationToken);
    }
}

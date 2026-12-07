using PulseForms.Infrastructure;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Worker;

public sealed class SurveyChangedConsumer(WorkerDb db, JobScheduler scheduler, SurveyProjectionStore projections, TimeProvider clock) : IConsumer<SurveyChanged>
{
    public async Task Consume(ConsumeContext<SurveyChanged> context)
    {
        var e = context.Message;
        var ct = context.CancellationToken;
        if (await projections.Processed(e.EventId, ct)) return;
        // Upsert + row lock handles simultaneous first events from different publishers.
        var projection = await projections.LockOrCreate(e, ct);
        // The event-id table is the durable business idempotency key, independent of broker MessageId.
        if (await projections.Processed(e.EventId, ct)) return;
        db.Events.Add(new ProcessedEvent { Id = e.EventId, SurveyId = e.SurveyId, Kind = e.IsVote ? "vote.accepted" : "survey.changed", CreatedAt = e.OccurredAt });
        if (e.Version > projection.Version)
        {
            projection.OwnerId = e.OwnerId; projection.Title = e.Title; projection.ResponseCount = e.ResponseCount;
            projection.Version = e.Version; projection.Status = e.Status; projection.NotifyOnVote = e.NotifyOnVote;
            projection.ReportMinutes = e.ReportMinutes; projection.ClosesAt = e.ClosesAt;
            await scheduler.Schedule(e, "Report", e.Status == SurveyStatus.Published && e.ReportMinutes > 0 ? clock.GetUtcNow().AddMinutes(e.ReportMinutes) : null, ct);
            await scheduler.Schedule(e, "Close", e.Status == SurveyStatus.Published ? e.ClosesAt : null, ct);
        }
        if (e.IsVote && e.NotifyOnVote)
            await context.Publish(new NotificationReady(e.EventId, e.OwnerId, e.SurveyId, e.Title,
                $"Получен новый ответ. Всего ответов: {e.ResponseCount}.", "vote", e.ResponseCount, e.OccurredAt, OperationContext.Current), ct);
        await db.SaveChangesAsync(ct);
    }
}

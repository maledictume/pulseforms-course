using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PulseForms.Infrastructure;
namespace PulseForms.Realtime;
// At-least-once after commit: a crash after SendAsync may replay the same stable notification Id.
public sealed class NotificationDispatcher(RealtimeDb db, INotificationSender sender, TimeProvider clock)
{
    public async Task<bool> Dispatch(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var batch = await db.Deliveries.FromSqlInterpolated($"SELECT * FROM realtime.\"NotificationDeliveries\" WHERE \"DeliveredAt\" IS NULL AND \"DueAt\" <= {now} ORDER BY \"DueAt\" FOR UPDATE SKIP LOCKED LIMIT 1").ToListAsync(ct);
        if (batch.Count == 0) return false;
        var delivery = batch[0]; var n = await db.Notifications.AsNoTracking().SingleAsync(n => n.Id == delivery.Id, ct);
        ActivityContext.TryParse(delivery.TraceParent, null, out var parent);
        using var activity = Telemetry.Activity.StartActivity("signalr.notification.send", ActivityKind.Producer, parent);
        using var operation = OperationContext.Begin(delivery.CorrelationId ?? n.Id.ToString("N"));
        activity?.SetTag("messaging.message.id", n.Id.ToString());
        delivery.Attempts++;
        try
        {
            await sender.Send(n.UserId, new NotificationDto(n.Id, n.SurveyId, n.Title, n.Message, n.Kind, n.ResponseCount, n.CreatedAt, n.Read, activity?.Id, OperationContext.Current), ct);
            delivery.DeliveredAt = clock.GetUtcNow();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error, e.GetType().Name);
            delivery.DueAt = clock.GetUtcNow().AddSeconds(Math.Min(300, 5 * delivery.Attempts));
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true;
    }
}

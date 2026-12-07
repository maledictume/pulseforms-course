using Microsoft.EntityFrameworkCore;
namespace PulseForms.Realtime;

public sealed class InboxService(RealtimeDb db, TimeProvider clock, ILogger<InboxService> logger)
{
    public Task<List<NotificationDto>> Get(Guid user, CancellationToken ct) => db.Notifications.AsNoTracking().Where(n => n.UserId == user).OrderByDescending(n => n.CreatedAt).Take(100)
        .Select(n => new NotificationDto(n.Id, n.SurveyId, n.Title, n.Message, n.Kind, n.ResponseCount, n.CreatedAt, n.Read, null)).ToListAsync(ct);
    public Task MarkRead(Guid user, CancellationToken ct) => db.Notifications.Where(n => n.UserId == user && !n.Read).ExecuteUpdateAsync(s => s.SetProperty(n => n.Read, true), ct);
    public async Task<bool> MarkReceived(Guid user, Guid id, CancellationToken ct)
    {
        if (!await db.Notifications.AnyAsync(n => n.Id == id && n.UserId == user, ct)) return false;
        await db.Deliveries.Where(d => d.Id == id && d.ReceivedAt == null).ExecuteUpdateAsync(s => s.SetProperty(d => d.ReceivedAt, clock.GetUtcNow()), ct);
        logger.LogInformation("SignalR notification {NotificationId} acknowledged by client", id);
        return true;
    }
}

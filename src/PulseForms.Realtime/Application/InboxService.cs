using Microsoft.EntityFrameworkCore;
namespace PulseForms.Realtime;

public sealed class InboxService(RealtimeDb db)
{
    public Task<List<NotificationDto>> Get(Guid user, CancellationToken ct) => db.Notifications.AsNoTracking().Where(n => n.UserId == user).OrderByDescending(n => n.CreatedAt).Take(100)
        .Select(n => new NotificationDto(n.Id, n.SurveyId, n.Title, n.Message, n.Kind, n.ResponseCount, n.CreatedAt, n.Read, null)).ToListAsync(ct);
    public Task MarkRead(Guid user, CancellationToken ct) => db.Notifications.Where(n => n.UserId == user && !n.Read).ExecuteUpdateAsync(s => s.SetProperty(n => n.Read, true), ct);
}

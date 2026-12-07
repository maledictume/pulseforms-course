using Microsoft.AspNetCore.SignalR;
namespace PulseForms.Realtime;

public interface INotificationSender
{
    Task Send(Guid userId, NotificationDto notification, CancellationToken ct);
}
public sealed class SignalRNotificationSender(IHubContext<NotificationsHub> hub) : INotificationSender
{
    public Task Send(Guid userId, NotificationDto notification, CancellationToken ct) => hub.Clients.User(userId.ToString()).SendAsync("notification", notification, ct);
}

using MassTransit;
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

public sealed record LiveNotification(Guid UserId, NotificationDto Notification);

public sealed class LiveConsumer(IHubContext<NotificationsHub> hub) : IConsumer<LiveNotification>
{
    public Task Consume(ConsumeContext<LiveNotification> context) => hub.Clients.User(context.Message.UserId.ToString())
        .SendAsync("notification", context.Message.Notification, context.CancellationToken);
}

public sealed class BroadcastSender(IPublishEndpoint publisher) : INotificationSender
{
    public Task Send(Guid userId, NotificationDto notification, CancellationToken ct) =>
        publisher.Publish(new LiveNotification(userId, notification), ct);
}

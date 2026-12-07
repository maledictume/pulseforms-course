using Microsoft.AspNetCore.SignalR;
namespace PulseForms.Realtime;

public static class DependencyInjection
{
    public static IServiceCollection AddRealtimeApplication(this IServiceCollection services)
    {
        services.AddControllers().AddApplicationPart(typeof(NotificationsHub).Assembly);
        services.AddSignalR(o => { o.EnableDetailedErrors = false; o.MaximumReceiveMessageSize = 8192; });
        services.AddSingleton<IUserIdProvider, SubjectUserIdProvider>(); services.AddScoped<InboxService>();
        services.AddScoped<INotificationSender, SignalRNotificationSender>(); services.AddScoped<NotificationDispatcher>(); services.AddHostedService<NotificationDeliveryWorker>(); return services;
    }
}

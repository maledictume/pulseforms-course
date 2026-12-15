using MassTransit;
using PulseForms.Domain;
using PulseForms.Infrastructure;
using PulseForms.Realtime;
var builder = WebApplication.CreateBuilder(args);
builder.AddDefaults("pulseforms-realtime"); builder.AddDatabase<RealtimeDb>("realtime");
var broadcast = builder.Configuration.GetValue<bool>("SignalR:Broadcast") && !builder.Environment.IsEnvironment("Testing");
builder.AddMessaging<RealtimeDb>(x =>
{
    x.AddConsumer<NotificationConsumer>();
    if (broadcast) x.AddConsumer<LiveConsumer>().Endpoint(e =>
    {
        e.Name = $"live-{Guid.NewGuid():N}";
        e.Temporary = true;
    });
});
builder.Services.AddRealtimeApplication();
if (broadcast) builder.Services.AddScoped<INotificationSender, BroadcastSender>();
var app = builder.Build(); app.UseDefaults(); app.MapControllers();
app.MapHub<NotificationsHub>("/realtime/hub", o => o.CloseOnAuthenticationExpiration = true);
await app.InitializeDatabase<RealtimeDb>(); app.Run();

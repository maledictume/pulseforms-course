using MassTransit;
using Microsoft.EntityFrameworkCore;
namespace PulseForms.Realtime;

public sealed class RealtimeDb(DbContextOptions<RealtimeDb> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationDelivery> Deliveries => Set<NotificationDelivery>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("realtime"); model.ApplyConfigurationsFromAssembly(typeof(RealtimeDb).Assembly);
        model.AddInboxStateEntity(); model.AddOutboxMessageEntity(); model.AddOutboxStateEntity();
    }
}

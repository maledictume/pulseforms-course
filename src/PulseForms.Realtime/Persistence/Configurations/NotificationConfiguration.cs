using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace PulseForms.Realtime;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder) => builder.HasIndex(n => new { n.UserId, n.CreatedAt });
}
public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.ToTable("NotificationDeliveries"); builder.HasIndex(d => new { d.DeliveredAt, d.DueAt });
        builder.HasOne<Notification>().WithOne().HasForeignKey<NotificationDelivery>(d => d.Id).OnDelete(DeleteBehavior.Cascade);
    }
}

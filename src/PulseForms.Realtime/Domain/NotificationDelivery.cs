namespace PulseForms.Realtime;

public sealed class NotificationDelivery
{
    public Guid Id { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset? ReceivedAt { get; set; }
    public string? TraceParent { get; set; }
}

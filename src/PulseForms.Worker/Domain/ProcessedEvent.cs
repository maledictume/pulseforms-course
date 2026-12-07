using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Worker;

public sealed class ProcessedEvent
{
    public Guid Id { get; set; }
    public Guid SurveyId { get; set; }
    public string Kind { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Worker;

public sealed class SurveyProjection
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public string Title { get; set; } = "";
    public int ResponseCount { get; set; }
    public long Version { get; set; }
    public SurveyStatus Status { get; set; }
    public bool NotifyOnVote { get; set; }
    public int ReportMinutes { get; set; }
    public DateTimeOffset? ClosesAt { get; set; }
}

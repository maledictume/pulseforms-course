using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
using PulseForms.Infrastructure;

namespace PulseForms.Api;

public sealed class Survey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public string Title { get; set; } = "";
    public string DefinitionJson { get; set; } = "{}";
    public SurveyStatus Status { get; set; }
    public bool Listed { get; set; }
    public int ResponseCount { get; set; }
    public long Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [NotMapped]
    public SurveyDefinition Definition
    {
        get => JsonSerializer.Deserialize<SurveyDefinition>(DefinitionJson)!;
        set
        {
            // PostgreSQL timestamps have microsecond precision; a millisecond UTC deadline round-trips across services.
            var normalized = value with { ClosesAt = value.ClosesAt is { } deadline ? DateTimeOffset.FromUnixTimeMilliseconds(deadline.ToUnixTimeMilliseconds()) : null };
            DefinitionJson = JsonSerializer.Serialize(normalized); Title = normalized.Title; Listed = normalized.Listed;
        }
    }
    public SurveyChanged Event(bool vote = false, DateTimeOffset? occurredAt = null) => new(Guid.NewGuid(), Id, OwnerId, Title, ResponseCount, Version,
        Status, Definition.NotifyOnVote, Definition.ReportMinutes, Definition.ClosesAt, vote, occurredAt ?? DateTimeOffset.UtcNow, OperationContext.Current);
}

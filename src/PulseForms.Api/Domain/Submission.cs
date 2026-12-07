using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Api;

public sealed class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SurveyId { get; set; }
    // Keyed hash, scoped to the survey. Never returned by owner/admin endpoints.
    public string VoterKey { get; set; } = "";
    public string AnswersJson { get; set; } = "[]";
    public int Score { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

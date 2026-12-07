using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Api;

public sealed class Upload
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SurveyId { get; set; }
    public string QuestionId { get; set; } = "";
    public string VoterKey { get; set; } = "";
    public string Name { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public byte[] Content { get; set; } = [];
    public bool Committed { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

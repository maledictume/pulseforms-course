using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
namespace PulseForms.Realtime;

public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid SurveyId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string Kind { get; set; } = "";
    public int ResponseCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public bool Read { get; set; }
}

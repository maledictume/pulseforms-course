using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
namespace PulseForms.Realtime;

public sealed class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) => connection.User?.FindFirstValue("sub");
}

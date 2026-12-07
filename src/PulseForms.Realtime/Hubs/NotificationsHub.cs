using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
namespace PulseForms.Realtime;

[Microsoft.AspNetCore.Authorization.Authorize]
public sealed class NotificationsHub : Hub;

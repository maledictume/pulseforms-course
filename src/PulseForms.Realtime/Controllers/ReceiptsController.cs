using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulseForms.Infrastructure;
namespace PulseForms.Realtime;

[ApiController, Authorize, Route("realtime/inbox")]
public sealed class ReceiptsController(RealtimeDb db, TimeProvider clock, ILogger<ReceiptsController> logger) : ControllerBase
{
    [HttpPost("{id:guid}/received")]
    public async Task<IActionResult> Received(Guid id, CancellationToken ct)
    {
        var user = User.UserId();
        if (!await db.Notifications.AnyAsync(n => n.Id == id && n.UserId == user, ct)) return NotFound();
        await db.Deliveries.Where(d => d.Id == id && d.ReceivedAt == null).ExecuteUpdateAsync(s => s.SetProperty(d => d.ReceivedAt, clock.GetUtcNow()), ct);
        logger.LogInformation("SignalR notification {NotificationId} acknowledged by client", id);
        return NoContent();
    }
}

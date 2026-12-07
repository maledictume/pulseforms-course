using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseForms.Infrastructure;
namespace PulseForms.Realtime;

[ApiController, Authorize, Route("realtime/inbox")]
public sealed class ReceiptsController(InboxService inbox) : ControllerBase
{
    [HttpPost("{id:guid}/received")]
    public async Task<IActionResult> Received(Guid id, CancellationToken ct)
    {
        return await inbox.MarkReceived(User.UserId(), id, ct) ? NoContent() : NotFound();
    }
}

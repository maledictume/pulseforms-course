using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PulseForms.Infrastructure;
namespace PulseForms.Realtime;

[ApiController, Authorize, Route("realtime/inbox")]
public sealed class InboxController(InboxService inbox) : ControllerBase
{
    [HttpGet] public async Task<IActionResult> Get(CancellationToken ct) => Ok(await inbox.Get(User.UserId(), ct));
    [HttpPost("read")] public async Task<IActionResult> Read(CancellationToken ct) { await inbox.MarkRead(User.UserId(), ct); return NoContent(); }
}

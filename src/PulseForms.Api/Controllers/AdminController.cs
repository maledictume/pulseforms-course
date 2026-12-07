using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController, Authorize(Roles = "Admin"), Route("api/admin")]
public sealed class AdminController(AdminService service, SurveyService surveys) : ControllerBase
{

    [HttpGet("overview")] public async Task<IActionResult> Overview(CancellationToken ct) => Ok(await service.Overview(ct));
    [HttpGet("surveys")] public async Task<IActionResult> List(CancellationToken ct) => Ok(await service.List(ct));
    [HttpPost("surveys/{id:guid}/archive")] public async Task<IActionResult> Archive(Guid id, CancellationToken ct) { await surveys.Archive(id, null, ct); return NoContent(); }

}

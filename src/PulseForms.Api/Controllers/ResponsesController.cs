using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController, Route("api/public")]
public sealed class ResponsesController(ResponseService service, RespondentIdentity identity) : ControllerBase
{

    [HttpPost("{id:guid}/responses"), EnableRateLimiting("submit")]
    public async Task<IActionResult> Submit(Guid id, SubmitAnswers input, CancellationToken ct) => Ok(await service.Submit(id, input, identity.Key(id, true)!, User.Identity?.IsAuthenticated == true, ct));

}

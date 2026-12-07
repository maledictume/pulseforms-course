using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController]
public sealed class ResultsController(ResultsService service, RespondentIdentity identity) : ControllerBase
{

    [HttpGet("api/public/{id:guid}/results")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct, int page = 1, int pageSize = 100) => Ok(await service.Get(id, User.Identity?.IsAuthenticated == true ? User.UserId() : null, identity.Key(id, false), page, pageSize, ct));
    [HttpGet("api/surveys/{id:guid}/export"), Authorize]
    public async Task Export(Guid id, CancellationToken ct)
    {
        var survey = await service.AuthorizeExport(id, User.UserId(), ct);
        Response.ContentType = "text/csv; charset=utf-8"; Response.Headers.ContentDisposition = "attachment; filename=results.csv";
        await using var writer = new StreamWriter(Response.Body, new System.Text.UTF8Encoding(true), leaveOpen: true);
        await foreach (var line in service.Export(survey, ct)) await writer.WriteLineAsync(line.AsMemory(), ct);
        await writer.FlushAsync(ct);
    }

}

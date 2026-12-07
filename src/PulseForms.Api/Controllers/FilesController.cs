using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController]
public sealed class FilesController(FileService service, RespondentIdentity identity) : ControllerBase
{

    [HttpPost("api/public/{id:guid}/files/{questionId}"), EnableRateLimiting("upload"), IgnoreAntiforgeryToken]
    public async Task<IActionResult> Upload(Guid id, string questionId, IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 5 * 1024 * 1024) throw new DomainException("Допустим файл до 5 МБ.");
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
        return Ok(await service.Upload(id, questionId, identity.Key(id, true)!, User.Identity?.IsAuthenticated == true, file.FileName, stream.ToArray(), ct));
    }
    [HttpGet("api/surveys/{id:guid}/files/{fileId:guid}"), Authorize]
    public async Task<IActionResult> Download(Guid id, Guid fileId, CancellationToken ct)
    {
        var f = await service.Download(id, fileId, User.UserId(), ct); return File(f.Content, "application/octet-stream", f.Name);
    }

}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController, Authorize, Route("api/surveys")]
public sealed class SurveysController(SurveyService service) : ControllerBase
{

    [HttpGet] public async Task<IActionResult> List(CancellationToken ct) => Ok(await service.List(User.UserId(), ct));
    [HttpGet("{id:guid}")] public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(await service.Get(id, User.UserId(), ct));
    [HttpPost]
    public async Task<IActionResult> Create(SurveyDefinition input, CancellationToken ct)
    {
        var result = await service.Create(input, User.UserId(), ct); return Created($"/api/surveys/{result.Id}", result);
    }
    [HttpPut("{id:guid}")] public async Task<IActionResult> Update(Guid id, UpdateSurvey input, CancellationToken ct) => Ok(await service.Update(id, input, User.UserId(), ct));
    [HttpPost("{id:guid}/status")] public async Task<IActionResult> Status(Guid id, ChangeStatus input, CancellationToken ct) => Ok(await service.ChangeStatus(id, input, User.UserId(), ct));
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Archive(Guid id, CancellationToken ct) { await service.Archive(id, User.UserId(), ct); return NoContent(); }
    [HttpPost("{id:guid}/duplicate")]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken ct)
    {
        var result = await service.Duplicate(id, User.UserId(), ct); return Created($"/api/surveys/{result.Id}", result);
    }

}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController, Route("api/catalog")]
public sealed class CatalogController(CatalogService service) : ControllerBase
{

    [HttpGet] public async Task<IActionResult> List(CancellationToken ct, string? search = null, int? page = null) => Ok(await service.List(search, page, ct));

}

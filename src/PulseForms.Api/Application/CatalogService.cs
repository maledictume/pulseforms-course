using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class CatalogService(ApiDb db)
{
    public async Task<CatalogPage> List(string? search, int? page, CancellationToken ct)
    {
        var query = db.Surveys.AsNoTracking().Where(s => s.Listed && s.Status == SurveyStatus.Published);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant(); if (term.Length > 200) throw new DomainException("Слишком длинный запрос.");
            query = query.Where(s => s.Title.ToLower().Contains(term));
        }
        var current = Math.Clamp(page ?? 1, 1, 10000);
        return new(current, await query.CountAsync(ct), await query.OrderByDescending(s => s.UpdatedAt).Skip((current - 1) * 24).Take(24)
            .Select(s => new CatalogItem(s.Id, s.Title, s.ResponseCount, s.UpdatedAt)).ToListAsync(ct));
    }
}

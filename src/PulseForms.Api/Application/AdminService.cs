using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class AdminService(ApiDb db)
{
    public async Task<AdminOverview> Overview(CancellationToken ct) => new(await db.Users.CountAsync(ct), await db.Surveys.CountAsync(ct), await db.Submissions.CountAsync(ct), await db.Surveys.CountAsync(s => s.Status == SurveyStatus.Published, ct));
    public Task<List<AdminSurvey>> List(CancellationToken ct) => db.Surveys.AsNoTracking().OrderByDescending(s => s.UpdatedAt).Take(200)
        .Select(s => new AdminSurvey(s.Id, s.Title, s.Status, s.ResponseCount, s.UpdatedAt, s.Version)).ToListAsync(ct);
}

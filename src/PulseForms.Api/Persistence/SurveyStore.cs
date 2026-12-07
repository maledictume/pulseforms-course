using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed class SurveyStore(ApiDb db)
{
    public async Task<Survey> Lock(Guid id, CancellationToken ct) => await db.Surveys
        .FromSqlInterpolated($"SELECT * FROM api.\"Surveys\" WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync(ct)
        ?? throw new DomainException("Опрос не найден.", 404);
    public async Task<Survey> Find(Guid id, CancellationToken ct) => await db.Surveys.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct)
        ?? throw new DomainException("Опрос не найден.", 404);
    public async Task<Survey> Owned(Guid id, Guid actor, CancellationToken ct)
    {
        var survey = await Find(id, ct); SurveyPolicy.DemandOwner(survey.OwnerId, actor); return survey;
    }
    public async Task<Survey> Public(Guid id, CancellationToken ct)
    {
        var s = await Find(id, ct);
        if (s.Status is SurveyStatus.Draft or SurveyStatus.Archived) throw new DomainException("Опрос недоступен.", 404);
        return s;
    }
}

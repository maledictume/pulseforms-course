using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Worker;

public sealed class SurveyProjectionStore(WorkerDb db)
{
    public Task<bool> Processed(Guid eventId, CancellationToken ct) => db.Events.AnyAsync(e => e.Id == eventId, ct);

    public async Task<SurveyProjection> LockOrCreate(SurveyChanged e, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO worker.\"Surveys\" (\"Id\", \"OwnerId\", \"Title\", \"ResponseCount\", \"Version\", \"Status\", \"NotifyOnVote\", \"ReportMinutes\") VALUES ({e.SurveyId}, {e.OwnerId}, {e.Title}, 0, 0, 0, false, 0) ON CONFLICT (\"Id\") DO NOTHING", ct);
        return await db.Surveys.FromSqlInterpolated($"SELECT * FROM worker.\"Surveys\" WHERE \"Id\" = {e.SurveyId} FOR UPDATE").SingleAsync(ct);
    }
}

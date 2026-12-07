using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Worker;

public sealed class JobScheduler(WorkerDb db, TimeProvider clock)
{
    public async Task Schedule(SurveyChanged e, string kind, DateTimeOffset? due, CancellationToken ct)
    {
        var job = await db.Jobs.SingleOrDefaultAsync(j => j.SurveyId == e.SurveyId && j.Kind == kind, ct);
        if (due is null)
        {
            if (job is not null) { job.Status = "Cancelled"; job.LeaseId = null; job.LeaseUntil = null; job.LastUpdated = clock.GetUtcNow(); }
            return;
        }
        if (job is null) { db.Jobs.Add(new Job { SurveyId = e.SurveyId, Kind = kind, DueAt = due.Value }); return; }
        // Failed jobs require an explicit operator decision; new votes must not erase retry history.
        if (job.Status == "Failed") return;
        // Votes must not postpone a periodic report; only restart cancelled/completed jobs or update the close deadline.
        if ((kind == "Close" && job.DueAt != due.Value) || job.Status is "Cancelled" or "Completed")
        {
            job.DueAt = due.Value; job.Status = "Pending"; job.Attempts = 0; job.LeaseId = null; job.LeaseUntil = null;
        }
        if (kind == "Report" && job.DueAt > due.Value) job.DueAt = due.Value;
        job.LastUpdated = clock.GetUtcNow();
    }
}

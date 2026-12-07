using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Worker;

public sealed class JobExecutor(WorkerDb db, CloseJobHandler close, ReportJobHandler report, TimeProvider clock, ILogger<JobExecutor> logger)
{
    public async Task Run(Guid id, Guid token, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var start = Stopwatch.GetTimestamp();
        using var activity = Telemetry.Activity.StartActivity("job.execute", ActivityKind.Internal);
        using var operation = OperationContext.Begin(id.ToString("N"));
        activity?.SetTag("job.id", id);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var job = await db.Jobs.FromSqlInterpolated($"SELECT * FROM worker.\"Jobs\" WHERE \"Id\" = {id} FOR UPDATE").SingleAsync(ct);
            if (job.LeaseId != token || job.Status != "Running" || job.LeaseUntil <= clock.GetUtcNow()) return;
            var survey = await db.Surveys.AsNoTracking().SingleAsync(s => s.Id == job.SurveyId, ct);
            activity?.SetTag("job.kind", job.Kind);
            if (survey.Status != SurveyStatus.Published) job.Status = "Cancelled";
            else if (job.Kind == "Close") await close.Execute(job, survey, ct);
            else if (job.Kind == "Report") await report.Execute(job, survey, ct);
            else throw new InvalidOperationException("Unknown job kind.");
            job.LeaseId = null; job.LeaseUntil = null; job.LastUpdated = clock.GetUtcNow(); job.LastError = null;
            await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Telemetry.JobErrors.Add(1); logger.LogError(ex, "Job {JobId} failed", id);
            db.ChangeTracker.Clear(); var now = clock.GetUtcNow();
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE worker.\"Jobs\" SET \"Status\" = CASE WHEN \"Attempts\" >= {JobRetryPolicy.MaximumAttempts} THEN 'Failed' ELSE 'Pending' END, \"DueAt\" = {now + JobRetryPolicy.Delay}, \"LastUpdated\" = {now}, \"LastError\" = {ex.GetType().Name}, \"LeaseId\" = NULL, \"LeaseUntil\" = NULL WHERE \"Id\" = {id} AND \"LeaseId\" = {token}", ct);
        }
        finally { Telemetry.JobDuration.Record(Stopwatch.GetElapsedTime(start).TotalSeconds); }
    }
}

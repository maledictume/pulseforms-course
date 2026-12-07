using Microsoft.EntityFrameworkCore;
namespace PulseForms.Worker;

public sealed class JobStore(WorkerDb db, TimeProvider clock)
{
    public Task<long> Pending(CancellationToken ct) => db.Jobs.LongCountAsync(j => j.Status == "Pending" || j.Status == "Running", ct);
    public async Task<Job?> Claim(CancellationToken ct)
    {
        var now = clock.GetUtcNow(); var token = Guid.NewGuid(); var expiry = now + JobRetryPolicy.LeaseDuration;
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE worker.\"Jobs\" SET \"Status\" = 'Failed', \"LastError\" = 'LeaseExpired', \"LeaseId\" = NULL, \"LeaseUntil\" = NULL, \"LastUpdated\" = {now} WHERE \"Status\" = 'Running' AND \"LeaseUntil\" < {now} AND \"Attempts\" >= {JobRetryPolicy.MaximumAttempts}", ct);
        var jobs = await db.Jobs.FromSqlInterpolated($"UPDATE worker.\"Jobs\" SET \"Status\" = 'Running', \"LeaseId\" = {token}, \"LeaseUntil\" = {expiry}, \"LastUpdated\" = {now}, \"Attempts\" = \"Attempts\" + 1 WHERE \"Id\" = (SELECT \"Id\" FROM worker.\"Jobs\" WHERE ((\"Status\" = 'Pending' AND \"DueAt\" <= {now}) OR (\"Status\" = 'Running' AND \"LeaseUntil\" < {now})) ORDER BY \"DueAt\" FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *").ToListAsync(ct);
        return jobs.SingleOrDefault();
    }
}

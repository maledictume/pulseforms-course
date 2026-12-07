using PulseForms.Infrastructure;
namespace PulseForms.Worker;

public sealed class JobRunner(IServiceScopeFactory scopes, ILogger<JobRunner> logger) : BackgroundService
{
    private long _pending;
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var gauge = Telemetry.Meter.CreateObservableGauge("tasks_pending_total", () => Interlocked.Read(ref _pending));
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            do
            {
                try
                {
                    using var operation = OperationContext.Begin();
                    await using var scope = scopes.CreateAsyncScope();
                    var store = scope.ServiceProvider.GetRequiredService<JobStore>();
                    Interlocked.Exchange(ref _pending, await store.Pending(ct));
                    var job = await store.Claim(ct);
                    if (job is not null) await scope.ServiceProvider.GetRequiredService<JobExecutor>().Run(job.Id, job.LeaseId!.Value, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception e) { logger.LogError(e, "Job poll failed"); }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally { GC.KeepAlive(gauge); }
    }
}

using Microsoft.EntityFrameworkCore;

namespace PulseForms.Api;

// Uploaded files are not attached to a response until final submission. Abandoned files expire after 24 hours.
public sealed class UploadCleanup(IServiceScopeFactory scopes, ILogger<UploadCleanup> logger, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApiDb>();
                var threshold = clock.GetUtcNow().AddDays(-1);
                var deleted = await db.Uploads.Where(u => !u.Committed && u.CreatedAt < threshold).ExecuteDeleteAsync(stoppingToken);
                logger.LogInformation("Removed {Count} abandoned uploads", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { logger.LogError(e, "Upload cleanup failed"); }
        }
    }
}

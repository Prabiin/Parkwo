using ParkingApp.Application.Jobs.Notifications;
using ParkingApp.Application.Settings;

namespace ParkingApp.Job.Jobs;

/// <summary>
/// Resolves due BackOffice campaigns into queued notifications. Pushing those
/// rows is handled independently by <see cref="NotificationDispatchJob"/>.
/// </summary>
public sealed class CampaignDispatchJob(
    IServiceScopeFactory scopeFactory,
    CampaignDispatchOptions options,
    IJobRunRecorder recorder,
    ILogger<CampaignDispatchJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, options.IntervalSeconds));
        await JobRunReporting.StartedAsync(recorder, JobCatalog.CampaignDispatch, JobCatalog.Every(interval),
            interval, options.Enabled, DateTimeOffset.UtcNow, stoppingToken);

        if (!options.Enabled)
        {
            logger.LogInformation("Campaign dispatch job is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(interval);

        do
        {
            // Campaigns stay queued after a failure; the next tick retries.
            await JobRunReporting.RunAsync(recorder, logger, JobCatalog.CampaignDispatch, async ct =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handled = await scope.ServiceProvider.GetRequiredService<CampaignDispatchService>()
                    .RunAsync(ct);

                if (handled > 0)
                    logger.LogInformation("Fanned out {Count} notification campaign(s).", handled);

                return handled == 0 ? "No campaigns due" : $"Fanned out {handled} campaign(s)";
            }, () => DateTimeOffset.UtcNow + interval, stoppingToken);
        }
        while (await JobTimer.WaitAsync(timer, stoppingToken));
    }
}

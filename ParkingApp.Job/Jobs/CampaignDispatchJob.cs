using ParkingApp.Application.Jobs.Notifications;

namespace ParkingApp.Job.Jobs;

/// <summary>
/// Resolves due BackOffice campaigns into queued notifications. Pushing those
/// rows is handled independently by <see cref="NotificationDispatchJob"/>.
/// </summary>
public sealed class CampaignDispatchJob(
    IServiceScopeFactory scopeFactory,
    CampaignDispatchOptions options,
    ILogger<CampaignDispatchJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("Campaign dispatch job is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.IntervalSeconds)));

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handled = await scope.ServiceProvider.GetRequiredService<CampaignDispatchService>()
                    .RunAsync(stoppingToken);

                if (handled > 0)
                    logger.LogInformation("Fanned out {Count} notification campaign(s).", handled);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Campaigns stay queued; the next tick retries. Never crash the host.
                logger.LogError(ex, "Campaign dispatch run failed.");
            }
        }
        while (await JobTimer.WaitAsync(timer, stoppingToken));
    }
}

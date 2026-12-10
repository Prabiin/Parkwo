using ParkingApp.Application.Jobs.Withdrawals;
using ParkingApp.Application.Settings;

namespace ParkingApp.Job.Jobs;

public sealed class WithdrawalProcessingJobOptions
{
    public const string SectionName = "Jobs:WithdrawalProcessing";

    public bool Enabled { get; set; } = true;

    /// <summary>How often approved withdrawals are picked up. Default: hourly.</summary>
    public int IntervalMinutes { get; set; } = 60;
}

/// <summary>
/// Runs <see cref="WithdrawalProcessingService"/> on start-up and then every
/// <see cref="WithdrawalProcessingJobOptions.IntervalMinutes"/>. Picks up
/// withdrawals BackOffice has approved, hands them to the bank, and emails
/// receipts for the ones marked paid. A failed run is retried on the next tick.
/// </summary>
public sealed class WithdrawalProcessingJob(
    IServiceScopeFactory scopeFactory,
    WithdrawalProcessingJobOptions options,
    IJobRunRecorder recorder,
    ILogger<WithdrawalProcessingJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.IntervalMinutes));
        await JobRunReporting.StartedAsync(recorder, JobCatalog.WithdrawalProcessing, JobCatalog.Every(interval),
            interval, options.Enabled, DateTimeOffset.UtcNow, stoppingToken);

        if (!options.Enabled)
        {
            logger.LogInformation("Withdrawal processing job is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(interval);

        do
        {
            await JobRunReporting.RunAsync(recorder, logger, JobCatalog.WithdrawalProcessing, async ct =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var (sent, failed, receipts) = await scope.ServiceProvider
                    .GetRequiredService<WithdrawalProcessingService>().RunAsync(ct);
                return $"Sent {sent} to the bank, {failed} failed, {receipts} receipt(s) emailed";
            }, () => DateTimeOffset.UtcNow + interval, stoppingToken);
        }
        while (await JobTimer.WaitAsync(timer, stoppingToken));
    }
}

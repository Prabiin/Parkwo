using ParkingApp.Application.Jobs.Withdrawals;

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
/// receipts for the ones marked paid.
/// </summary>
public sealed class WithdrawalProcessingJob(
    IServiceScopeFactory scopeFactory,
    WithdrawalProcessingJobOptions options,
    ILogger<WithdrawalProcessingJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("Withdrawal processing job is disabled.");
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, options.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            await RunOnceAsync(stoppingToken);
        }
        while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<WithdrawalProcessingService>();
            await service.RunAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed run is retried on the next tick; never crash the host.
            logger.LogError(ex, "Withdrawal processing run failed.");
        }
    }
}

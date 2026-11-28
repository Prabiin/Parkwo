using ParkingApp.Application.Jobs.BookingReminders;
using ParkingApp.Application.Jobs.Notifications;

namespace ParkingApp.Job.Jobs;

public sealed class NotificationDispatchJobOptions
{
    public const string SectionName = "Jobs:NotificationDispatch";

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How often the queue is checked. This is the worst-case delay between a
    /// booking being paid and the gate's phone buzzing, so keep it short.
    /// </summary>
    public int IntervalSeconds { get; set; } = 5;
}

/// <summary>
/// Delivers queued notifications through Firebase every
/// <see cref="NotificationDispatchJobOptions.IntervalSeconds"/>. When a run
/// finds a full batch it keeps going straight away, so a burst (a busy lot's
/// morning) drains without waiting a tick per hundred.
/// </summary>
public sealed class NotificationDispatchJob(
    IServiceScopeFactory scopeFactory,
    NotificationDispatchJobOptions options,
    ILogger<NotificationDispatchJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("Notification dispatch job is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.IntervalSeconds)));

        do
        {
            try
            {
                int handled;
                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    handled = await scope.ServiceProvider.GetRequiredService<NotificationDispatchService>()
                        .DispatchBatchAsync(stoppingToken);
                }
                while (handled >= NotificationDispatchService.BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Rows stay queued; the next tick retries. Never crash the host.
                logger.LogError(ex, "Notification dispatch run failed.");
            }
        }
        while (await JobTimer.WaitAsync(timer, stoppingToken));
    }
}

/// <summary>
/// Sends "starting soon" / "rider arriving" and "time almost up" reminders.
/// See <see cref="BookingReminderService"/>.
/// </summary>
public sealed class BookingReminderJob(
    IServiceScopeFactory scopeFactory,
    BookingReminderOptions options,
    ILogger<BookingReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(10, options.IntervalSeconds)));

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var (arrivals, endings) = await scope.ServiceProvider.GetRequiredService<BookingReminderService>()
                    .RunAsync(stoppingToken);

                if (arrivals + endings > 0)
                    logger.LogInformation("Queued {Arrivals} arrival and {Endings} ending reminder(s).", arrivals, endings);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Booking reminder run failed.");
            }
        }
        while (await JobTimer.WaitAsync(timer, stoppingToken));
    }
}

internal static class JobTimer
{
    public static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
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
}

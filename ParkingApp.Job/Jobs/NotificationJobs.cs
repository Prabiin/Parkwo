using ParkingApp.Application.Jobs.BookingReminders;
using ParkingApp.Application.Jobs.Notifications;
using ParkingApp.Application.Settings;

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
    IJobRunRecorder recorder,
    ILogger<NotificationDispatchJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, options.IntervalSeconds));
        await JobRunReporting.StartedAsync(recorder, JobCatalog.NotificationDispatch, JobCatalog.Every(interval),
            interval, options.Enabled, DateTimeOffset.UtcNow, stoppingToken);

        if (!options.Enabled)
        {
            logger.LogInformation("Notification dispatch job is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(interval);

        do
        {
            // Rows stay queued after a failure; the next tick retries.
            await JobRunReporting.RunAsync(recorder, logger, JobCatalog.NotificationDispatch, async ct =>
            {
                int handled, total = 0;
                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    handled = await scope.ServiceProvider.GetRequiredService<NotificationDispatchService>()
                        .DispatchBatchAsync(ct);
                    total += handled;
                }
                while (handled >= NotificationDispatchService.BatchSize && !ct.IsCancellationRequested);

                return total == 0 ? "Nothing to send" : $"Handled {total} notification(s)";
            }, () => DateTimeOffset.UtcNow + interval, stoppingToken);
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
    IJobRunRecorder recorder,
    ILogger<BookingReminderJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(10, options.IntervalSeconds));
        var schedule = $"{JobCatalog.Every(interval)}; arrival reminder {options.ArrivalLeadMinutes} min before start; "
                       + $"ending reminders {string.Join(", ", options.EndingLeadMinutes)} min before end";
        await JobRunReporting.StartedAsync(recorder, JobCatalog.BookingReminders, schedule,
            interval, true, DateTimeOffset.UtcNow, stoppingToken);

        using var timer = new PeriodicTimer(interval);

        do
        {
            await JobRunReporting.RunAsync(recorder, logger, JobCatalog.BookingReminders, async ct =>
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var (arrivals, endings) = await scope.ServiceProvider.GetRequiredService<BookingReminderService>()
                    .RunAsync(ct);

                if (arrivals + endings > 0)
                    logger.LogInformation("Queued {Arrivals} arrival and {Endings} ending reminder(s).", arrivals, endings);

                return $"Queued {arrivals} arrival and {endings} ending reminder(s)";
            }, () => DateTimeOffset.UtcNow + interval, stoppingToken);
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

using ParkingApp.Application.Jobs.Birthday;
using ParkingApp.Application.Settings;
using ParkingApp.Job.Scheduling;

namespace ParkingApp.Job.Jobs;

public sealed class BirthdayEmailJobOptions
{
    public const string SectionName = "Jobs:BirthdayEmail";

    public bool Enabled { get; set; } = true;

    /// <summary>Kathmandu local time, "HH:mm".</summary>
    public string RunAt { get; set; } = "08:00";
}

/// <summary>
/// Runs <see cref="BirthdayGreetingService"/> once a day. On start-up it also
/// runs immediately if today's time has already passed, so a deploy or crash
/// in the morning does not skip a day; the service itself never greets anyone
/// twice, so the extra run is harmless. A failed run never kills the worker;
/// tomorrow's run still happens.
/// </summary>
public sealed class BirthdayEmailJob(
    IServiceScopeFactory scopeFactory,
    BirthdayEmailJobOptions options,
    IJobRunRecorder recorder,
    ILogger<BirthdayEmailJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var schedule = new DailySchedule(TimeOnly.Parse(options.RunAt));
        await JobRunReporting.StartedAsync(recorder, JobCatalog.BirthdayEmail,
            $"Daily at {options.RunAt} Nepal time", TimeSpan.FromDays(1), options.Enabled,
            schedule.IsDueToday(DateTimeOffset.UtcNow) ? DateTimeOffset.UtcNow : schedule.NextRunAfter(DateTimeOffset.UtcNow),
            stoppingToken);

        if (!options.Enabled)
        {
            logger.LogInformation("Birthday email job is disabled.");
            return;
        }

        if (schedule.IsDueToday(DateTimeOffset.UtcNow))
            await RunOnceAsync(schedule, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var next = schedule.NextRunAfter(DateTimeOffset.UtcNow);
            logger.LogInformation("Next birthday email run at {NextRunUtc:u}.", next);

            try
            {
                await Task.Delay(next - DateTimeOffset.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RunOnceAsync(schedule, stoppingToken);
        }
    }

    private Task RunOnceAsync(DailySchedule schedule, CancellationToken stoppingToken)
        => JobRunReporting.RunAsync(recorder, logger, JobCatalog.BirthdayEmail, async ct =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sent = await scope.ServiceProvider.GetRequiredService<BirthdayGreetingService>()
                .RunAsync(DailySchedule.LocalDate(DateTimeOffset.UtcNow), ct);
            return $"Greeted {sent} rider(s)";
        }, () => schedule.NextRunAfter(DateTimeOffset.UtcNow), stoppingToken);
}

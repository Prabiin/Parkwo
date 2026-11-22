using ParkingApp.Application.Jobs.Birthday;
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
/// twice, so the extra run is harmless.
/// </summary>
public sealed class BirthdayEmailJob(
    IServiceScopeFactory scopeFactory,
    BirthdayEmailJobOptions options,
    ILogger<BirthdayEmailJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            logger.LogInformation("Birthday email job is disabled.");
            return;
        }

        var schedule = new DailySchedule(TimeOnly.Parse(options.RunAt));

        if (schedule.IsDueToday(DateTimeOffset.UtcNow))
            await RunOnceAsync(stoppingToken);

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

            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<BirthdayGreetingService>();
            await service.RunAsync(DailySchedule.LocalDate(DateTimeOffset.UtcNow), stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never let one bad run kill the worker; tomorrow's run still happens.
            logger.LogError(ex, "Birthday email run failed.");
        }
    }
}

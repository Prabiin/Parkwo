using ParkingApp.Application.Settings;

namespace ParkingApp.Job.Jobs;

/// <summary>
/// Runs one pass of a job and reports it to the BackOffice job status panel
/// (Settings &gt; Job status). A failed pass is logged and reported, never
/// thrown, so one bad run cannot stop the worker.
/// </summary>
internal static class JobRunReporting
{
    public static async Task RunAsync(
        IJobRunRecorder recorder,
        ILogger logger,
        string jobKey,
        Func<CancellationToken, Task<string?>> work,
        Func<DateTimeOffset?> nextRunAtUtc,
        CancellationToken stoppingToken)
    {
        var started = DateTimeOffset.UtcNow;
        try
        {
            var summary = await work(stoppingToken);
            await recorder.FinishedAsync(jobKey, started, true, summary, null, nextRunAtUtc(), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{JobKey} run failed.", jobKey);
            await recorder.FinishedAsync(jobKey, started, false, null, ex.Message, nextRunAtUtc(), stoppingToken);
        }
    }

    /// <summary>Reports the schedule in use; a disabled job reports that and stops.</summary>
    public static Task StartedAsync(
        IJobRunRecorder recorder, string jobKey, string schedule, TimeSpan every, bool enabled,
        DateTimeOffset? firstRunAtUtc, CancellationToken stoppingToken)
        => recorder.StartedAsync(jobKey, enabled ? schedule : $"{schedule} (switched off)", every, enabled,
            firstRunAtUtc, stoppingToken);
}

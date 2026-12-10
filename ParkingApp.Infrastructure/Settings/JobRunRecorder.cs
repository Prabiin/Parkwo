using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Settings;
using ParkingApp.Domain;

namespace ParkingApp.Infrastructure.Settings;

/// <summary>Writes each job's latest run to the JobRuns table (one row per job).</summary>
public sealed class JobRunRecorder(
    IServiceScopeFactory scopeFactory,
    ILogger<JobRunRecorder> logger) : IJobRunRecorder
{
    public Task StartedAsync(string jobKey, string schedule, TimeSpan expectedEvery, bool isEnabled,
        DateTimeOffset? nextRunAtUtc, CancellationToken cancellationToken = default)
        => UpsertAsync(jobKey, run =>
        {
            run.Schedule = schedule;
            run.ExpectedEverySeconds = (int)Math.Min(int.MaxValue, expectedEvery.TotalSeconds);
            run.IsEnabled = isEnabled;
            run.NextRunAtUtc = isEnabled ? nextRunAtUtc : null;
            if (!isEnabled)
                run.LastOutcome = "Disabled";
        }, cancellationToken);

    public Task FinishedAsync(string jobKey, DateTimeOffset startedAtUtc, bool succeeded, string? summary,
        string? error, DateTimeOffset? nextRunAtUtc, CancellationToken cancellationToken = default)
        => UpsertAsync(jobKey, run =>
        {
            var finished = DateTimeOffset.UtcNow;
            run.LastStartedAtUtc = startedAtUtc;
            run.LastFinishedAtUtc = finished;
            run.LastDurationMs = (long)(finished - startedAtUtc).TotalMilliseconds;
            run.LastOutcome = succeeded ? "Succeeded" : "Failed";
            run.LastSummary = Cut(summary, 500);
            run.LastError = succeeded ? null : Cut(error, 1000);
            run.NextRunAtUtc = nextRunAtUtc;
            if (succeeded)
                run.LastSucceededAtUtc = finished;
        }, cancellationToken);

    private async Task UpsertAsync(string jobKey, Action<JobRun> apply, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

            var run = await context.JobRuns.FirstOrDefaultAsync(r => r.JobKey == jobKey, cancellationToken);
            if (run is null)
            {
                run = new JobRun { JobKey = jobKey, Schedule = "" };
                context.JobRuns.Add(run);
            }

            apply(run);
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The status panel is for visibility only; never let it stop a job.
            logger.LogWarning(ex, "Could not record the {JobKey} run.", jobKey);
        }
    }

    private static string? Cut(string? text, int max)
        => text is null || text.Length <= max ? text : text[..(max - 3)] + "...";
}

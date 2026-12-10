using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.Settings;

/// <summary>A background job as BackOffice explains it.</summary>
public sealed record JobDefinition(
    string Key,
    string Name,
    string Description,
    string Affects,
    string ScheduleSettings);

/// <summary>
/// Every job the job process runs, in plain words. Schedules are environment
/// settings (changed with a redeploy of the job), so the status panel only
/// shows them; this says which variable controls each one.
/// </summary>
public static class JobCatalog
{
    public const string NotificationDispatch = "NotificationDispatch";
    public const string CampaignDispatch = "CampaignDispatch";
    public const string BookingReminders = "BookingReminders";
    public const string WithdrawalProcessing = "WithdrawalProcessing";
    public const string BirthdayEmail = "BirthdayEmail";

    public static readonly IReadOnlyList<JobDefinition> All =
    [
        new(NotificationDispatch, "Push notification sender",
            "Sends queued push notifications (booking paid, rider arriving, time almost up, campaigns) to phones through Firebase.",
            "Rider app, gate staff app",
            "Jobs__NotificationDispatch__IntervalSeconds, Jobs__NotificationDispatch__Enabled"),
        new(CampaignDispatch, "Campaign fan-out",
            "Turns BackOffice notification campaigns that are due into one notification per person in the audience. The push notification sender then delivers them.",
            "BackOffice Notifications",
            "Jobs__CampaignDispatch__IntervalSeconds, Jobs__CampaignDispatch__Enabled"),
        new(BookingReminders, "Booking reminders",
            "Queues \"your booking starts soon\" for riders, \"rider arriving\" for gate staff, and \"time almost up\" before a booking ends.",
            "Rider app, gate staff app",
            "Jobs__BookingReminders__IntervalSeconds, Jobs__BookingReminders__ArrivalLeadMinutes, Jobs__BookingReminders__EndingLeadMinutes"),
        new(WithdrawalProcessing, "Owner withdrawal processing",
            "Hands withdrawals approved in BackOffice to the bank and emails receipts for the ones marked paid.",
            "Owner app, BackOffice Withdrawals",
            "Jobs__WithdrawalProcessing__IntervalMinutes, Jobs__WithdrawalProcessing__Enabled"),
        new(BirthdayEmail, "Birthday emails",
            "Emails a birthday greeting to riders whose birthday is today (Nepal time). Never greets anyone twice in a day.",
            "Rider email",
            "Jobs__BirthdayEmail__RunAt, Jobs__BirthdayEmail__Enabled")
    ];

    /// <summary>"Every 30 seconds", "Every hour", ...</summary>
    public static string Every(TimeSpan interval)
    {
        if (interval.TotalSeconds < 60)
            return interval.TotalSeconds == 1 ? "Every second" : $"Every {interval.TotalSeconds:0} seconds";
        if (interval.TotalMinutes < 60)
            return interval.TotalMinutes == 1 ? "Every minute" : $"Every {interval.TotalMinutes:0.#} minutes";
        return interval.TotalHours == 1 ? "Every hour" : $"Every {interval.TotalHours:0.#} hours";
    }
}

/// <summary>Lets a job report its schedule and each run, for the status panel.</summary>
public interface IJobRunRecorder
{
    /// <summary>Called once when the job starts: what schedule it is using.</summary>
    Task StartedAsync(string jobKey, string schedule, TimeSpan expectedEvery, bool isEnabled,
        DateTimeOffset? nextRunAtUtc, CancellationToken cancellationToken = default);

    /// <summary>Called after every run. Never throws: a failed write must not stop the job.</summary>
    Task FinishedAsync(string jobKey, DateTimeOffset startedAtUtc, bool succeeded, string? summary,
        string? error, DateTimeOffset? nextRunAtUtc, CancellationToken cancellationToken = default);
}

public sealed record JobStatusDto(
    string Key,
    string Name,
    string Description,
    string Affects,
    string Schedule,
    string ScheduleSettings,
    bool IsEnabled,
    string Status,
    string StatusText,
    DateTimeOffset? LastRunAtUtc,
    DateTimeOffset? LastSucceededAtUtc,
    long? LastDurationMs,
    string? LastSummary,
    string? LastError,
    DateTimeOffset? NextRunAtUtc);

public sealed record GetJobStatusesQuery : IRequestResult<GetJobStatusesQuery, IReadOnlyList<JobStatusDto>>;

public sealed class GetJobStatusesQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetJobStatusesQuery, IReadOnlyList<JobStatusDto>>
{
    public async Task<Result<IReadOnlyList<JobStatusDto>>> Handle(
        GetJobStatusesQuery request,
        CancellationToken cancellationToken = default)
    {
        var runs = await context.JobRuns.AsNoTracking().ToDictionaryAsync(r => r.JobKey, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var statuses = JobCatalog.All.Select(job =>
        {
            runs.TryGetValue(job.Key, out var run);
            var (status, text) = JobHealth.Assess(run, now);
            return new JobStatusDto(
                job.Key, job.Name, job.Description, job.Affects,
                run?.Schedule ?? "Not reported yet",
                job.ScheduleSettings,
                run?.IsEnabled ?? false,
                status, text,
                run?.LastFinishedAtUtc,
                run?.LastSucceededAtUtc,
                run?.LastDurationMs,
                run?.LastSummary,
                run?.LastError,
                run?.NextRunAtUtc);
        }).ToList();

        return Result<IReadOnlyList<JobStatusDto>>.Success(statuses);
    }
}

public static class JobHealth
{
    /// <summary>
    /// Healthy: last run worked and on time. Failing: last run threw.
    /// Late: no run for three times its schedule (the job process may be down).
    /// Disabled / NotStarted: switched off, or the job process never reported.
    /// </summary>
    public static (string Status, string Text) Assess(Domain.JobRun? run, DateTimeOffset now)
    {
        if (run is null)
            return ("NotStarted", "The job process has not reported this job yet.");
        if (!run.IsEnabled)
            return ("Disabled", "Switched off in the job's environment settings.");

        var grace = TimeSpan.FromSeconds(Math.Max(60, run.ExpectedEverySeconds * 3L));
        var lastActivity = run.LastFinishedAtUtc ?? run.LastStartedAtUtc;

        if (lastActivity is null || now - lastActivity > grace)
        {
            if (run.NextRunAtUtc is { } next && next > now && lastActivity is null)
                return ("Waiting", "Started; waiting for its first scheduled run.");
            return ("Late", "Has not run when expected. The job process may be stopped.");
        }

        return run.LastOutcome == "Failed"
            ? ("Failing", "The last run failed. It retries on the next run.")
            : ("Healthy", "Running on schedule.");
    }
}

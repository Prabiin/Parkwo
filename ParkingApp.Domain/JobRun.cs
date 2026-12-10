namespace ParkingApp.Domain;

/// <summary>
/// The latest run of one background job, written by the job process and shown
/// read-only in BackOffice Settings so anyone can see what runs, how often and
/// whether it is healthy. One row per job, overwritten on every run.
/// </summary>
public class JobRun
{
    /// <summary>Job key, e.g. "BookingReminders".</summary>
    public string JobKey { get; set; } = default!;

    /// <summary>The schedule the job process is actually using, in words ("Every 30 seconds").</summary>
    public string Schedule { get; set; } = default!;

    /// <summary>Longest normal gap between runs, used to flag a job that stopped running.</summary>
    public int ExpectedEverySeconds { get; set; }

    /// <summary>False when the job is switched off in its environment settings.</summary>
    public bool IsEnabled { get; set; }

    public DateTimeOffset? LastStartedAtUtc { get; set; }
    public DateTimeOffset? LastFinishedAtUtc { get; set; }
    public DateTimeOffset? LastSucceededAtUtc { get; set; }

    /// <summary>Succeeded, Failed or Disabled.</summary>
    public string? LastOutcome { get; set; }

    /// <summary>What the last run did, e.g. "Sent 3 notifications".</summary>
    public string? LastSummary { get; set; }

    /// <summary>Error message of the last failed run; cleared by a success.</summary>
    public string? LastError { get; set; }

    public long? LastDurationMs { get; set; }
    public DateTimeOffset? NextRunAtUtc { get; set; }
}

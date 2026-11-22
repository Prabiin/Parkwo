namespace ParkingApp.Job.Scheduling;

/// <summary>
/// "Once a day at HH:mm Kathmandu time". Kept tiny on purpose: the jobs we
/// have are daily, and a scheduler library can replace this when they are not.
/// </summary>
public sealed class DailySchedule(TimeOnly runAtLocal)
{
    private static readonly TimeZoneInfo Kathmandu = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kathmandu");

    public TimeOnly RunAtLocal { get; } = runAtLocal;

    /// <summary>The next run strictly after <paramref name="nowUtc"/>.</summary>
    public DateTimeOffset NextRunAfter(DateTimeOffset nowUtc)
    {
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, Kathmandu);
        var today = DateOnly.FromDateTime(localNow.DateTime);

        var candidate = ToUtc(today, RunAtLocal);
        return candidate > nowUtc ? candidate : ToUtc(today.AddDays(1), RunAtLocal);
    }

    /// <summary>True when today's run time has already passed (used to catch up after a restart).</summary>
    public bool IsDueToday(DateTimeOffset nowUtc)
    {
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, Kathmandu);
        return TimeOnly.FromDateTime(localNow.DateTime) >= RunAtLocal;
    }

    public static DateOnly LocalDate(DateTimeOffset utc)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, Kathmandu).DateTime);

    private static DateTimeOffset ToUtc(DateOnly localDate, TimeOnly localTime)
    {
        var local = localDate.ToDateTime(localTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Kathmandu.GetUtcOffset(local)).ToUniversalTime();
    }
}

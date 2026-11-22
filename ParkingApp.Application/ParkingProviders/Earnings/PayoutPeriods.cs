using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Earnings;

/// <summary>
/// Weekly and monthly payout periods on the Kathmandu calendar. A week runs
/// Sunday 00:00 to the next Sunday 00:00 (Nepal's working week starts on
/// Sunday); a month is the calendar month.
/// </summary>
public static class PayoutPeriods
{
    private static readonly TimeZoneInfo Kathmandu = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kathmandu");

    /// <summary>Start (UTC) of the period containing <paramref name="nowUtc"/>.</summary>
    public static DateTimeOffset CurrentPeriodStart(PayoutFrequencyEnum frequency, DateTimeOffset nowUtc)
    {
        var today = LocalDate(nowUtc);
        var start = frequency == PayoutFrequencyEnum.Weekly
            ? today.AddDays(-(int)today.DayOfWeek)
            : new DateOnly(today.Year, today.Month, 1);
        return StartOfLocalDayUtc(start);
    }

    public static DateTimeOffset PreviousPeriodStart(PayoutFrequencyEnum frequency, DateTimeOffset periodStartUtc)
    {
        var local = LocalDate(periodStartUtc);
        return StartOfLocalDayUtc(frequency == PayoutFrequencyEnum.Weekly ? local.AddDays(-7) : local.AddMonths(-1));
    }

    public static DateTimeOffset NextPeriodStart(PayoutFrequencyEnum frequency, DateTimeOffset periodStartUtc)
    {
        var local = LocalDate(periodStartUtc);
        return StartOfLocalDayUtc(frequency == PayoutFrequencyEnum.Weekly ? local.AddDays(7) : local.AddMonths(1));
    }

    /// <summary>
    /// Everything earned before the returned instant may be withdrawn now: the
    /// start of the current period once the holding days after it have passed,
    /// otherwise the start of the previous period. Also returns when the next
    /// period's earnings become withdrawable, for the "available on" hint.
    /// </summary>
    public static (DateTimeOffset WithdrawableUntilUtc, DateTimeOffset NextReleaseAtUtc) Cutoff(
        PayoutFrequencyEnum frequency, DateTimeOffset nowUtc, int holdingDays)
    {
        var current = CurrentPeriodStart(frequency, nowUtc);
        var hold = TimeSpan.FromDays(Math.Max(0, holdingDays));

        return nowUtc >= current + hold
            ? (current, NextPeriodStart(frequency, current) + hold)
            : (PreviousPeriodStart(frequency, current), current + hold);
    }

    private static DateOnly LocalDate(DateTimeOffset utc)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, Kathmandu).DateTime);

    private static DateTimeOffset StartOfLocalDayUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, Kathmandu.GetUtcOffset(local)).ToUniversalTime();
    }
}

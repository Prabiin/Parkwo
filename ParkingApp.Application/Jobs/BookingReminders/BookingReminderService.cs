using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Jobs.BookingReminders;

public sealed class BookingReminderOptions
{
    public const string SectionName = "Jobs:BookingReminders";

    /// <summary>How often the job looks for bookings to remind about.</summary>
    public int IntervalSeconds { get; set; } = 60;

    /// <summary>How long before the booked start the rider is reminded and the gate is told who is coming.</summary>
    public int ArrivalLeadMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes before the paid window ends at which the rider is warned, in
    /// descending order. Each warning is sent once. The entry after the last
    /// lead is the "time ended" warning at EndsAtUtc.
    /// </summary>
    public int[] EndingLeadMinutes { get; set; } = [15, 10, 5];
}

/// <summary>
/// Time-based booking notifications, which no request triggers:
/// <list type="bullet">
/// <item>"starts soon" to the rider and "rider arriving" to the facility's
/// gate staff, <see cref="BookingReminderOptions.ArrivalLeadMinutes"/> before a
/// confirmed booking starts;</item>
/// <item>one "time almost up" warning at each of
/// <see cref="BookingReminderOptions.EndingLeadMinutes"/>, then a "time ended"
/// warning at the end of the paid window, to a parked rider.</item>
/// </list>
/// Each stage is stamped on the booking in the same save as its notification,
/// so a stage is sent once however often this runs. A booking that starts
/// inside the window skips the stages already missed. Walk-ins are skipped:
/// the rider is already standing at the gate.
/// </summary>
public sealed class BookingReminderService(
    IApplicationDbContext context,
    INotificationWriter notifications,
    BookingReminderOptions options,
    IOptions<PassSettings> passSettings)
{
    private const int BatchSize = 200;

    public async Task<(int Arrivals, int Endings)> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var arrivalHorizon = now.AddMinutes(options.ArrivalLeadMinutes);
        var leads = options.EndingLeadMinutes
            .Where(minutes => minutes > 0)
            .Distinct()
            .OrderByDescending(minutes => minutes)
            .ToArray();
        var endingHorizon = leads.Length == 0 ? now : now.AddMinutes(leads[0]);

        var arriving = await context.Bookings
            .Include(b => b.Facility)
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Where(b => b.Status == BookingStatusEnum.Confirmed
                        && !b.IsWalkInBooking
                        && !b.IsDeleted
                        && b.StartReminderSentAtUtc == null
                        && b.StartsAtUtc <= arrivalHorizon
                        && b.EndsAtUtc > now)
            .OrderBy(b => b.StartsAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var booking in arriving)
        {
            var facilityName = booking.Facility?.Name ?? "your parking";

            if (booking.UserId is { } userId)
                notifications.ToUser(userId, NotificationMessages.BookingStartingSoon(booking, facilityName));

            await notifications.ToFacilityStaffAsync(booking.FacilityId,
                NotificationMessages.StaffRiderArriving(booking, booking.Vehicle?.VehicleNumber, booking.User?.FullName),
                cancellationToken);

            booking.MarkStartReminderSent(now);
        }

        var ending = await context.Bookings
            .Include(b => b.Facility)
            .Where(b => b.Status == BookingStatusEnum.Active
                        && b.UserId != null
                        && !b.IsWalkInBooking
                        && !b.IsDeleted
                        && b.EndReminderStage < leads.Length + 1
                        && b.EndsAtUtc <= endingHorizon)
            .OrderBy(b => b.EndsAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var endings = 0;
        foreach (var booking in ending)
        {
            var remainingMinutes = (booking.EndsAtUtc - now).TotalMinutes;
            var dueStage = DueStage(remainingMinutes, leads);
            if (dueStage <= booking.EndReminderStage)
                continue;

            var facilityName = booking.Facility?.Name ?? "your parking";
            var message = dueStage > leads.Length
                ? NotificationMessages.BookingTimeEnded(booking, facilityName, passSettings.Value.OverstayGraceMinutes)
                : NotificationMessages.BookingEndingSoon(booking, facilityName, leads[dueStage - 1]);

            notifications.ToUser(booking.UserId!.Value, message);
            booking.MarkEndReminderSent(dueStage, now);
            endings++;
        }

        if (arriving.Count + endings > 0)
            await context.SaveChangesAsync(cancellationToken);

        return (arriving.Count, endings);
    }

    /// <summary>
    /// The stage whose window has been reached: 1..N for the configured leads
    /// (descending), N+1 once the paid time has ended. Returns 0 before the
    /// first lead and for an empty lead list.
    /// </summary>
    public static int DueStage(double remainingMinutes, int[] leads)
    {
        if (remainingMinutes <= 0 && leads.Length > 0)
            return leads.Length + 1;

        for (var i = leads.Length - 1; i >= 0; i--)
        {
            if (remainingMinutes <= leads[i])
                return i + 1;
        }

        return 0;
    }
}

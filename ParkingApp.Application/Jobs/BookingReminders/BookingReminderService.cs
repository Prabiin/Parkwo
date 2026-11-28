using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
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

    /// <summary>How long before the paid window ends a parked rider is warned about overstay.</summary>
    public int EndingLeadMinutes { get; set; } = 10;
}

/// <summary>
/// Time-based booking notifications, which no request triggers:
/// <list type="bullet">
/// <item>"starts soon" to the rider and "rider arriving" to the facility's
/// gate staff, <see cref="BookingReminderOptions.ArrivalLeadMinutes"/> before a
/// confirmed booking starts;</item>
/// <item>"time almost up" to a parked rider,
/// <see cref="BookingReminderOptions.EndingLeadMinutes"/> before the paid
/// window ends.</item>
/// </list>
/// Each booking is stamped when its reminder goes out, in the same save as the
/// notification rows, so a reminder is sent once however often this runs.
/// Walk-ins are skipped: the rider is already standing at the gate.
/// </summary>
public sealed class BookingReminderService(
    IApplicationDbContext context,
    INotificationWriter notifications,
    BookingReminderOptions options)
{
    private const int BatchSize = 200;

    public async Task<(int Arrivals, int Endings)> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var arrivalHorizon = now.AddMinutes(options.ArrivalLeadMinutes);
        var endingHorizon = now.AddMinutes(options.EndingLeadMinutes);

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
                        && !b.IsDeleted
                        && b.EndReminderSentAtUtc == null
                        && b.EndsAtUtc <= endingHorizon
                        && b.EndsAtUtc > now)
            .OrderBy(b => b.EndsAtUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var booking in ending)
        {
            notifications.ToUser(booking.UserId!.Value,
                NotificationMessages.BookingEndingSoon(booking, booking.Facility?.Name ?? "your parking"));
            booking.MarkEndReminderSent(now);
        }

        if (arriving.Count + ending.Count > 0)
            await context.SaveChangesAsync(cancellationToken);

        return (arriving.Count, ending.Count);
    }
}

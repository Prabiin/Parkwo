using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Commands.ScanGate;

/// <summary>
/// The one way a stay is closed at the gate, whether the pass was scanned or
/// staff confirmed the exit by hand. Both callers find and lock the booking
/// their own way, then hand it here, so the clock, the overstay price, the
/// rider's notification and the response can never differ between the two.
/// The caller owns the transaction and commits after this returns.
/// </summary>
public static class GateExit
{
    public static async Task<ScanGateResponse> CompleteAsync(
        IApplicationDbContext context,
        INotificationWriter notifications,
        PassSettings settings,
        Domain.Booking booking,
        Guid staffId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        booking.Complete(now, staffId);

        // Priced only after Complete(), because that is what fills in
        // OverstayMinutes, and snapshotted onto the row in the same
        // transaction as the exit itself: the figure staff see, the figure
        // the rider is shown and the figure eventually charged are one
        // number, frozen here. Null means nothing is owed — on time, inside
        // the grace window, or a facility that prices the stay at zero.
        var charge = OverstayPricing.Calculate(
            booking.PricePerHourNpr,
            booking.OverstayMinutes,
            settings.OverstayGraceMinutes);

        if (charge is { } overstayCharge)
            booking.RecordOverstayCharge(overstayCharge.BillableHours, overstayCharge.AmountPaisa);

        // Saved with the exit itself. An overstay message doubles as the
        // checkout notice, so the rider gets one push, not two.
        if (booking.UserId is { } riderId)
            notifications.ToUser(riderId, charge is not null
                ? NotificationMessages.OverstayChargeDue(booking, booking.Facility?.Name ?? "the parking")
                : NotificationMessages.CheckedOut(booking, booking.Facility?.Name ?? "the parking"));

        await context.SaveChangesAsync(cancellationToken);

        var isOverstay = StayCalculator.IsOverstay(booking.OverstayMinutes, settings.OverstayGraceMinutes);
        var outcome = isOverstay ? ScanOutcomeEnum.Overstay : ScanOutcomeEnum.Accepted;

        return new ScanGateResponse(
            ScanTypeEnum.Exit,
            outcome,
            outcome.ToDescription(),
            booking.Id,
            booking.Vehicle?.VehicleNumber ?? booking.WalkInPlateNumber ?? string.Empty,
            booking.VehicleType,
            booking.VehicleType.ToDescription(),
            booking.StartsAtUtc,
            booking.EndsAtUtc,
            booking.EnteredAtUtc,
            booking.ExitedAtUtc,
            booking.SpaceReleasedAtUtc,
            booking.ActualStayMinutes,
            booking.OverstayMinutes,
            settings.EarlyEntryGraceMinutes,
            settings.OverstayGraceMinutes,
            charge is not null,
            charge?.BillableHours,
            charge?.AmountPaisa,
            now,
            OverstayPricing.DescribeExitMessage(booking.OverstayMinutes, settings.OverstayGraceMinutes, charge));
    }

    /// <summary>Why an exit was refused, in words the attendant can act on.</summary>
    public static string Refusal(ScanOutcomeEnum outcome, BookingStatusEnum status)
        => outcome switch
        {
            ScanOutcomeEnum.AlreadyClosed => "This booking is already closed out.",
            ScanOutcomeEnum.NotCheckedIn when status == BookingStatusEnum.PendingPayment =>
                "This booking has not been paid.",
            _ => "No entry scan was recorded for this booking, so there is no stay to close."
        };
}

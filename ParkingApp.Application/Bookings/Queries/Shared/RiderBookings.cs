using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Queries.Shared;

public static class RiderBookings
{
    /// <summary>Statuses whose prepaid charge was actually collected.</summary>
    private static readonly BookingStatusEnum[] PaidStatuses =
    [
        BookingStatusEnum.Confirmed,
        BookingStatusEnum.Active,
        BookingStatusEnum.Completed
    ];

    /// <summary>
    /// Bookings still ahead of the rider: paid and not yet over, parked right
    /// now, or an unpaid hold that has not lapsed.
    /// </summary>
    public static IQueryable<Booking> Upcoming(IQueryable<Booking> source, DateTimeOffset nowUtc)
        => source.Where(b => b.Status == BookingStatusEnum.Confirmed
                             || b.Status == BookingStatusEnum.Active
                             || (b.Status == BookingStatusEnum.PendingPayment && b.HoldExpiresAtUtc > nowUtc));

    /// <summary>Everything that is no longer upcoming: finished, cancelled or lapsed.</summary>
    public static IQueryable<Booking> History(IQueryable<Booking> source, DateTimeOffset nowUtc)
        => source.Where(b => b.Status == BookingStatusEnum.Completed
                             || b.Status == BookingStatusEnum.Cancelled
                             || b.Status == BookingStatusEnum.Expired
                             || b.Status == BookingStatusEnum.Refunded
                             || (b.Status == BookingStatusEnum.PendingPayment && b.HoldExpiresAtUtc <= nowUtc));

    /// <summary>
    /// The shared SQL projection. "Settled" uses the same test as the
    /// create-booking gate: a completed or refunded overstay payment exists.
    /// </summary>
    public static IQueryable<RiderBookingRow> Project(IApplicationDbContext context, IQueryable<Booking> source)
        => source.Select(b => new RiderBookingRow
        {
            Id = b.Id,
            Status = b.Status,
            FacilityId = b.FacilityId,
            FacilityName = b.Facility!.Name,
            FacilityAddress = b.Facility!.Address,
            VehicleId = b.VehicleId,
            VehicleName = b.Vehicle != null ? b.Vehicle.Name : null,
            VehicleNumber = b.Vehicle != null ? b.Vehicle.VehicleNumber : b.WalkInPlateNumber,
            VehicleType = b.VehicleType,
            StartsAtUtc = b.StartsAtUtc,
            EndsAtUtc = b.EndsAtUtc,
            HoldExpiresAtUtc = b.HoldExpiresAtUtc,
            EnteredAtUtc = b.EnteredAtUtc,
            ExitedAtUtc = b.ExitedAtUtc,
            ActualStayMinutes = b.ActualStayMinutes,
            TotalAmountNpr = b.TotalAmountNpr,
            OverstayAmountPaisa = b.OverstayAmountPaisa,
            OverstaySettled = context.OverstayPayments.Any(p => p.BookingId == b.Id
                && (p.Status == PaymentStatusEnum.Completed || p.Status == PaymentStatusEnum.Refunded))
        });

    public static RiderBookingItemResponse ToResponse(RiderBookingRow r, DateTimeOffset nowUtc)
    {
        var status = r.Status == BookingStatusEnum.PendingPayment && r.HoldExpiresAtUtc <= nowUtc
            ? BookingStatusEnum.Expired
            : r.Status;

        var overstayNpr = r.OverstayAmountPaisa is { } paisa ? BookingPricing.ToNpr(paisa) : (decimal?)null;
        var overstayDue = overstayNpr is not null && !r.OverstaySettled;

        var totalPaid = (PaidStatuses.Contains(r.Status) ? r.TotalAmountNpr : 0m)
                        + (overstayNpr is not null && r.OverstaySettled ? overstayNpr.Value : 0m);

        return new RiderBookingItemResponse(
            r.Id,
            status,
            status.ToDescription(),
            r.FacilityId,
            r.FacilityName,
            r.FacilityAddress,
            r.VehicleId,
            r.VehicleName,
            r.VehicleNumber ?? string.Empty,
            r.VehicleType,
            r.VehicleType.ToDescription(),
            r.StartsAtUtc,
            r.EndsAtUtc,
            LocalTime.Format(r.StartsAtUtc),
            LocalTime.Format(r.EndsAtUtc),
            status == BookingStatusEnum.PendingPayment ? r.HoldExpiresAtUtc : null,
            r.EnteredAtUtc,
            r.ExitedAtUtc,
            r.ActualStayMinutes,
            r.TotalAmountNpr,
            overstayNpr,
            overstayDue,
            totalPaid);
    }
}

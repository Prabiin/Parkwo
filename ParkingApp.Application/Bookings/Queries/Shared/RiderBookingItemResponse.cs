using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Queries.Shared;

/// <summary>
/// One booking as the rider's Bookings tab, Home card and active-stay screen
/// show it. <see cref="Status"/> is the effective status: an unpaid hold whose
/// 5-minute window has lapsed reads as Expired even before anything has
/// written that to the row.
/// </summary>
public sealed record RiderBookingItemResponse(
    Guid BookingId,
    BookingStatusEnum Status,
    string StatusDescription,
    Guid FacilityId,
    string FacilityName,
    string FacilityAddress,
    Guid? VehicleId,
    string? VehicleName,
    string VehicleNumber,
    VehicleTypeEnum VehicleType,
    string VehicleTypeDescription,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string StartsAtLocal,
    string EndsAtLocal,
    DateTimeOffset? HoldExpiresAtUtc,
    DateTimeOffset? EnteredAtUtc,
    DateTimeOffset? ExitedAtUtc,
    int? ActualStayMinutes,
    decimal BookingAmountNpr,
    decimal? OverstayAmountNpr,
    bool OverstayDue,
    decimal TotalPaidNpr);

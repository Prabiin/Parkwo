using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Queries.Shared;

/// <summary>
/// The columns a <see cref="RiderBookingItemResponse"/> is built from. A
/// class (not an anonymous type) so the same SQL projection is shared by the
/// list and the active-booking queries.
/// </summary>
public sealed class RiderBookingRow
{
    public Guid Id { get; init; }
    public BookingStatusEnum Status { get; init; }
    public Guid FacilityId { get; init; }
    public string FacilityName { get; init; } = default!;
    public string FacilityAddress { get; init; } = default!;
    public Guid? VehicleId { get; init; }
    public string? VehicleName { get; init; }
    public string? VehicleNumber { get; init; }
    public VehicleTypeEnum VehicleType { get; init; }
    public DateTimeOffset StartsAtUtc { get; init; }
    public DateTimeOffset EndsAtUtc { get; init; }
    public DateTimeOffset HoldExpiresAtUtc { get; init; }
    public DateTimeOffset? EnteredAtUtc { get; init; }
    public DateTimeOffset? ExitedAtUtc { get; init; }
    public int? ActualStayMinutes { get; init; }
    public decimal TotalAmountNpr { get; init; }
    public long? OverstayAmountPaisa { get; init; }
    public bool OverstaySettled { get; init; }
}

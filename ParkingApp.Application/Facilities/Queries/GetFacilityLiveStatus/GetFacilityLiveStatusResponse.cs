using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Queries.GetFacilityLiveStatus;

/// <param name="Occupied">Vehicles parked inside right now (scanned in, not out).</param>
/// <param name="Reserved">Paid bookings whose window covers the next hour but whose vehicle has not arrived yet.</param>
/// <param name="OnHold">Unpaid 5-minute checkout holds, still inside their hold window.</param>
/// <param name="Available">
/// Capacity minus the three above. Uses the same next-hour window as the rider
/// map, so the owner sees exactly the number riders are offered.
/// </param>
public sealed record LiveSpaceStatusResponse(
    VehicleTypeEnum VehicleType,
    string VehicleTypeDescription,
    int Capacity,
    int Occupied,
    int Reserved,
    int OnHold,
    int Available);

/// <param name="GrossNpr">Everything riders paid for this lot in the period (bookings + overstay).</param>
/// <param name="PlatformFeeNpr">Parkwo's share of that.</param>
/// <param name="ProviderEarningsNpr">What the owner earned: gross minus Parkwo's share.</param>
public sealed record RevenuePeriodResponse(
    string Period,
    decimal GrossNpr,
    decimal OnlineGrossNpr,
    decimal CashGrossNpr,
    decimal PlatformFeeNpr,
    decimal ProviderEarningsNpr,
    int PaidBookings);

public sealed record GetFacilityLiveStatusResponse(
    Guid FacilityId,
    string FacilityName,
    ApprovalStatusEnum ApprovalStatus,
    string ApprovalStatusDescription,
    DateTimeOffset AsOfUtc,
    string AsOfLocal,
    IReadOnlyList<LiveSpaceStatusResponse> Spaces,
    IReadOnlyList<RevenuePeriodResponse> Revenue);

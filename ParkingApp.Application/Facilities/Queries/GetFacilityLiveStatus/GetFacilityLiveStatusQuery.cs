using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Queries.GetFacilityLiveStatus;

/// <summary>
/// The owner's "My parking lots" live panel: what is happening at the lot
/// right now, per vehicle type, plus the revenue it has earned. Visible to the
/// individual owner and to members of the owning organization only.
/// </summary>
public sealed record GetFacilityLiveStatusQuery(Guid FacilityId)
    : IRequestResult<GetFacilityLiveStatusQuery, GetFacilityLiveStatusResponse>;

public sealed class GetFacilityLiveStatusQueryHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser)
    : IRequestResultHandler<GetFacilityLiveStatusQuery, GetFacilityLiveStatusResponse>
{
    public async Task<Result<GetFacilityLiveStatusResponse>> Handle(
        GetFacilityLiveStatusQuery request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<GetFacilityLiveStatusResponse>.Failure("Authentication required.", 401);

        var facility = await context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.Id == request.FacilityId)
            .Select(f => new
            {
                f.Id,
                f.Name,
                f.ProviderId,
                f.ApprovalStatus,
                f.TwoWheelerOccupancy,
                f.FourWheelerOccupancy
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (facility is null)
            return Result<GetFacilityLiveStatusResponse>.Failure("Parking facility not found.", 404);

        var canView = await context.ParkingProviders
            .AnyAsync(p => p.Id == facility.ProviderId
                           && (p.OwnerUserId == userId
                               || (p.OwnerOrganizationId != null
                                   && context.UserOrganizations.Any(m =>
                                       m.OrganizationId == p.OwnerOrganizationId
                                       && m.UserId == userId))),
                cancellationToken);

        if (!canView)
            return Result<GetFacilityLiveStatusResponse>.Failure(
                "Only the owner or the owning organization can view this lot's status.", 403);

        var now = DateTimeOffset.UtcNow;
        var window = AvailabilityWindows.StartingNow(now);

        var live = await context.Bookings
            .AsNoTracking()
            .Where(b => b.FacilityId == facility.Id
                        && !b.IsDeleted
                        && BookingAvailability.OccupyingStatuses.Contains(b.Status)
                        && b.StartsAtUtc < window.ToUtc
                        && b.EndsAtUtc > window.FromUtc)
            .Select(b => new
            {
                b.VehicleType,
                b.Status,
                b.HoldExpiresAtUtc,
                b.SpaceReleasedAtUtc,
                b.StartsAtUtc,
                b.EndsAtUtc
            })
            .ToListAsync(cancellationToken);

        // Counted in memory for the same reason every availability feed is:
        // lapsed holds and early exits free their space lazily.
        var counted = live
            .Where(b => BookingAvailability.ConsumesCapacity(b.Status, b.HoldExpiresAtUtc, b.SpaceReleasedAtUtc, now)
                        && BookingAvailability.Overlaps(
                            b.StartsAtUtc,
                            BookingAvailability.EffectiveEnd(b.EndsAtUtc, b.SpaceReleasedAtUtc),
                            window.FromUtc,
                            window.ToUtc))
            .ToList();

        var spaces = new List<LiveSpaceStatusResponse>(2);
        foreach (var (type, capacity) in new[]
                 {
                     (VehicleTypeEnum.TwoWheeler, facility.TwoWheelerOccupancy),
                     (VehicleTypeEnum.FourWheeler, facility.FourWheelerOccupancy)
                 })
        {
            if (capacity <= 0)
                continue;

            var ofType = counted.Where(b => b.VehicleType == type).ToList();
            var occupied = ofType.Count(b => b.Status == BookingStatusEnum.Active);
            var reserved = ofType.Count(b => b.Status == BookingStatusEnum.Confirmed);
            var onHold = ofType.Count(b => b.Status == BookingStatusEnum.PendingPayment);

            spaces.Add(new LiveSpaceStatusResponse(
                type,
                type.ToDescription(),
                capacity,
                occupied,
                reserved,
                onHold,
                BookingAvailability.Available(capacity, occupied + reserved + onHold)));
        }

        var today = LocalTime.Today();
        var startOfToday = LocalTime.StartOfLocalDayUtc(today);
        var startOfMonth = LocalTime.StartOfLocalDayUtc(new DateOnly(today.Year, today.Month, 1));

        var revenue = new List<RevenuePeriodResponse>
        {
            await RevenueSinceAsync("Today", facility.Id, startOfToday, cancellationToken),
            await RevenueSinceAsync("This month", facility.Id, startOfMonth, cancellationToken),
            await RevenueSinceAsync("All time", facility.Id, null, cancellationToken)
        };

        return Result<GetFacilityLiveStatusResponse>.Success(new GetFacilityLiveStatusResponse(
            facility.Id,
            facility.Name,
            facility.ApprovalStatus,
            facility.ApprovalStatus.ToDescription(),
            now,
            LocalTime.Format(now),
            spaces,
            revenue));
    }

    /// <summary>
    /// Money actually collected (completed gateway payments only; refunded or
    /// failed ones never count), bucketed by when it was paid.
    /// </summary>
    private async Task<RevenuePeriodResponse> RevenueSinceAsync(
        string label, Guid facilityId, DateTimeOffset? fromUtc, CancellationToken cancellationToken)
    {
        var prepaid = context.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed && p.Booking!.FacilityId == facilityId);

        var overstay = context.OverstayPayments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed && p.Booking!.FacilityId == facilityId);

        if (fromUtc is { } from)
        {
            prepaid = prepaid.Where(p => p.PaidAtUtc >= from);
            overstay = overstay.Where(p => p.PaidAtUtc >= from);
        }

        var prepaidPaisa = await prepaid.SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var prepaidFees = await prepaid.SumAsync(p => (decimal?)p.Booking!.PlatformFeeNpr, cancellationToken) ?? 0m;
        var paidBookings = await prepaid.Select(p => p.BookingId).Distinct().CountAsync(cancellationToken);
        var overstayPaisa = await overstay.SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var prepaidOnlinePaisa = await prepaid
            .Where(p => p.Method == PaymentMethodEnum.Online)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var prepaidCashPaisa = await prepaid
            .Where(p => p.Method == PaymentMethodEnum.Cash)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var overstayOnlinePaisa = await overstay
            .Where(p => p.Method == PaymentMethodEnum.Online)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var overstayCashPaisa = await overstay
            .Where(p => p.Method == PaymentMethodEnum.Cash)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;

        var gross = BookingPricing.ToNpr(prepaidPaisa + overstayPaisa);
        var online = BookingPricing.ToNpr(prepaidOnlinePaisa + overstayOnlinePaisa);
        var cash = BookingPricing.ToNpr(prepaidCashPaisa + overstayCashPaisa);

        return new RevenuePeriodResponse(label, gross, online, cash, prepaidFees, gross - prepaidFees, paidBookings);
    }
}

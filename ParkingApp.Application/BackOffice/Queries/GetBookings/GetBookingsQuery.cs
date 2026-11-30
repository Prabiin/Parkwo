using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetBookings;

public sealed record BookingListItemResponse(
    Guid BookingId,
    BookingStatusEnum Status,
    string StatusDescription,
    bool IsWalkInBooking,
    bool IsDeleted,
    Guid FacilityId,
    string FacilityName,
    Guid ProviderId,
    Guid? UserId,
    string? RiderName,
    string? RiderPhone,
    string? PlateNumber,
    VehicleTypeEnum VehicleType,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    int BillableHours,
    decimal TotalAmountNpr,
    decimal PlatformFeeNpr,
    decimal ProviderAmountNpr,
    int OverstayMinutes,
    long? OverstayAmountPaisa,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Totals over every booking that matches the filters (not just the current
/// page). Revenue only counts bookings that were actually paid for —
/// confirmed, active or completed — so abandoned holds don't inflate it.
/// </summary>
public sealed record BookingSummaryResponse(
    int TotalBookings,
    int PaidBookings,
    int WalkInBookings,
    int CancelledBookings,
    int ExpiredBookings,
    decimal GrossAmountNpr,
    decimal PlatformFeeNpr,
    decimal ProviderAmountNpr,
    long OverstayChargedPaisa);

public sealed record GetBookingsResponse(
    IReadOnlyList<BookingListItemResponse> Bookings,
    BookingSummaryResponse Summary,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>
/// BackOffice bookings list, newest first, with a summary over the whole
/// filtered set. The date range is on the booked window's start.
/// <see cref="Search"/> matches the rider's name or phone, the walk-in
/// snapshot fields, or the plate. Soft-deleted walk-ins are hidden unless
/// <see cref="IncludeDeleted"/> is set.
/// </summary>
public sealed record GetBookingsQuery(
    BookingStatusEnum? Status,
    Guid? FacilityId,
    Guid? ProviderId,
    Guid? UserId,
    bool? IsWalkIn,
    VehicleTypeEnum? VehicleType,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    string? Search,
    bool IncludeDeleted = false,
    int Page = 1,
    int PageSize = 20)
    : IRequestResult<GetBookingsQuery, GetBookingsResponse>;

public sealed class GetBookingsQueryValidator : AbstractValidator<GetBookingsQuery>
{
    public GetBookingsQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.VehicleType).IsInEnum().When(x => x.VehicleType.HasValue);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToUtc)
            .GreaterThanOrEqualTo(x => x.FromUtc)
            .When(x => x.FromUtc.HasValue && x.ToUtc.HasValue);
    }
}

public sealed class GetBookingsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetBookingsQuery, GetBookingsResponse>
{
    private static readonly BookingStatusEnum[] PaidStatuses =
        [BookingStatusEnum.Confirmed, BookingStatusEnum.Active, BookingStatusEnum.Completed];

    public async Task<Result<GetBookingsResponse>> Handle(GetBookingsQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetBookingsResponse>.Failure("Unauthorized.", 401);

        var query = Filter(context.Bookings.AsNoTracking(), request);
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetBookingsResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(b => b.Facility!.ProviderId == scope.CustomerProviderId);
        }

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new BookingSummaryResponse(
                g.Count(),
                g.Count(b => PaidStatuses.Contains(b.Status)),
                g.Count(b => b.IsWalkInBooking),
                g.Count(b => b.Status == BookingStatusEnum.Cancelled),
                g.Count(b => b.Status == BookingStatusEnum.Expired),
                g.Where(b => PaidStatuses.Contains(b.Status)).Sum(b => b.TotalAmountNpr),
                g.Where(b => PaidStatuses.Contains(b.Status)).Sum(b => b.PlatformFeeNpr),
                g.Where(b => PaidStatuses.Contains(b.Status)).Sum(b => b.ProviderAmountNpr),
                g.Sum(b => b.OverstayAmountPaisa ?? 0)))
            .FirstOrDefaultAsync(cancellationToken)
            ?? new BookingSummaryResponse(0, 0, 0, 0, 0, 0, 0, 0, 0);

        var rows = await query
            .OrderByDescending(b => b.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(b => new
            {
                b.Id,
                b.Status,
                b.IsWalkInBooking,
                b.IsDeleted,
                b.FacilityId,
                FacilityName = b.Facility!.Name,
                b.Facility.ProviderId,
                b.UserId,
                RiderName = b.IsWalkInBooking ? b.WalkInRiderName : b.User!.FullName,
                RiderPhone = b.IsWalkInBooking ? b.WalkInPhoneNumber : b.User!.PhoneNumber,
                PlateNumber = b.IsWalkInBooking ? b.WalkInPlateNumber : b.Vehicle!.VehicleNumber,
                b.VehicleType,
                b.StartsAtUtc,
                b.EndsAtUtc,
                b.BillableHours,
                b.TotalAmountNpr,
                b.PlatformFeeNpr,
                b.ProviderAmountNpr,
                b.OverstayMinutes,
                b.OverstayAmountPaisa,
                b.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new BookingListItemResponse(
                r.Id, r.Status, r.Status.ToDescription(), r.IsWalkInBooking, r.IsDeleted,
                r.FacilityId, r.FacilityName, r.ProviderId, r.UserId, r.RiderName, r.RiderPhone,
                r.PlateNumber, r.VehicleType, r.StartsAtUtc, r.EndsAtUtc, r.BillableHours,
                r.TotalAmountNpr, r.PlatformFeeNpr, r.ProviderAmountNpr, r.OverstayMinutes,
                r.OverstayAmountPaisa, r.CreatedAtUtc))
            .ToList();

        return Result<GetBookingsResponse>.Success(new GetBookingsResponse(
            items, summary, request.Page, request.PageSize, summary.TotalBookings));
    }

    private static IQueryable<Booking> Filter(IQueryable<Booking> query, GetBookingsQuery request)
    {
        if (!request.IncludeDeleted)
            query = query.Where(b => !b.IsDeleted);
        if (request.Status is { } status)
            query = query.Where(b => b.Status == status);
        if (request.FacilityId is { } facilityId)
            query = query.Where(b => b.FacilityId == facilityId);
        if (request.ProviderId is { } providerId)
            query = query.Where(b => b.Facility!.ProviderId == providerId);
        if (request.UserId is { } userId)
            query = query.Where(b => b.UserId == userId);
        if (request.IsWalkIn is { } isWalkIn)
            query = query.Where(b => b.IsWalkInBooking == isWalkIn);
        if (request.VehicleType is { } vehicleType)
            query = query.Where(b => b.VehicleType == vehicleType);
        if (request.FromUtc is { } from)
            query = query.Where(b => b.StartsAtUtc >= from);
        if (request.ToUtc is { } to)
            query = query.Where(b => b.StartsAtUtc <= to);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(b =>
                (b.User != null && ((b.User.FullName != null && b.User.FullName.ToLower().Contains(term))
                                    || b.User.PhoneNumber.Contains(term)))
                || (b.WalkInRiderName != null && b.WalkInRiderName.ToLower().Contains(term))
                || (b.WalkInPhoneNumber != null && b.WalkInPhoneNumber.Contains(term))
                || (b.WalkInPlateNumber != null && b.WalkInPlateNumber.ToLower().Contains(term))
                || (b.Vehicle != null && b.Vehicle.VehicleNumber.ToLower().Contains(term)));
        }

        return query;
    }
}

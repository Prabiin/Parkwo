using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Bookings.Queries.GetParkedVehicles;

/// <summary>
/// Every vehicle parked at one facility right now — app bookings and walk-ins
/// together — so an attendant can find a rider who lost their pass and let
/// them out with a confirmed exit. <see cref="Search"/> matches the plate, the
/// phone number or the name (case-insensitive, spaces ignored for plates).
/// </summary>
public sealed record GetParkedVehiclesQuery(Guid FacilityId, string? Search)
    : IRequestResult<GetParkedVehiclesQuery, GetParkedVehiclesResponse>;

public sealed record GetParkedVehiclesResponse(IReadOnlyList<ParkedVehicleItem> Items);

public sealed record ParkedVehicleItem(
    Guid BookingId,
    bool IsWalkIn,
    string PlateNumber,
    VehicleTypeEnum VehicleType,
    string VehicleTypeDescription,
    string RiderName,
    string PhoneNumber,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    DateTimeOffset? EnteredAtUtc,
    bool IsPastEndTime);

public sealed class GetParkedVehiclesQueryValidator : AbstractValidator<GetParkedVehiclesQuery>
{
    public GetParkedVehiclesQueryValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public sealed class GetParkedVehiclesQueryHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser)
    : IRequestResultHandler<GetParkedVehiclesQuery, GetParkedVehiclesResponse>
{
    private const int MaxRows = 200;

    public async Task<Result<GetParkedVehiclesResponse>> Handle(
        GetParkedVehiclesQuery request,
        CancellationToken cancellationToken = default)
    {
        var staffId = currentUser.StaffId;
        if (staffId is null)
            return Result<GetParkedVehiclesResponse>.Failure("Authentication required.", 401);

        if (!await GateAccess.CanScanAsync(context, staffId.Value, request.FacilityId, cancellationToken))
            return Result<GetParkedVehiclesResponse>.Failure(
                "You are not authorised to view vehicles at this facility.", 403);

        var rows = await context.Bookings
            .AsNoTracking()
            .Where(b => b.FacilityId == request.FacilityId
                        && b.Status == BookingStatusEnum.Active
                        && !b.IsDeleted)
            .OrderBy(b => b.EndsAtUtc)
            .Select(b => new
            {
                b.Id,
                b.IsWalkInBooking,
                Plate = b.Vehicle != null ? b.Vehicle.VehicleNumber : b.WalkInPlateNumber,
                b.VehicleType,
                Name = b.User != null ? b.User.FullName : b.WalkInRiderName,
                Phone = b.User != null ? b.User.PhoneNumber : b.WalkInPhoneNumber,
                b.StartsAtUtc,
                b.EndsAtUtc,
                b.EnteredAtUtc
            })
            .ToListAsync(cancellationToken);

        var term = Normalize(request.Search);
        var now = DateTimeOffset.UtcNow;

        var items = rows
            .Where(r => term.Length == 0
                        || Normalize(r.Plate).Contains(term)
                        || Normalize(r.Phone).Contains(term)
                        || Normalize(r.Name).Contains(term))
            .Take(MaxRows)
            .Select(r => new ParkedVehicleItem(
                r.Id,
                r.IsWalkInBooking,
                r.Plate ?? string.Empty,
                r.VehicleType,
                r.VehicleType.ToDescription(),
                r.Name ?? string.Empty,
                r.Phone ?? string.Empty,
                r.StartsAtUtc,
                r.EndsAtUtc,
                r.EnteredAtUtc,
                r.EndsAtUtc < now))
            .ToList();

        return Result<GetParkedVehiclesResponse>.Success(new GetParkedVehiclesResponse(items));
    }

    /// <summary>"BA 12 pa 3456" and "ba12PA3456" match each other.</summary>
    public static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : new string(value.Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToLowerInvariant();
}

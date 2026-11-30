using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Queries.GetAllFacilityLocations;

public sealed record GetAllFacilityLocationsQuery(
    VehicleTypeEnum? VehicleType,
    bool IncludeFree,
    string? Query)
    : IRequestResult<GetAllFacilityLocationsQuery, GetAllFacilityLocationsResponse>;

public sealed class GetAllFacilityLocationsQueryHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IImageUrlResolver imageUrls)
    : IRequestResultHandler<GetAllFacilityLocationsQuery, GetAllFacilityLocationsResponse>
{
    public async Task<Result<GetAllFacilityLocationsResponse>> Handle(
        GetAllFacilityLocationsQuery request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<GetAllFacilityLocationsResponse>.Failure("Authentication required.", 401);

        string? searchTerm = null;
        if (FacilityTextSearch.HasQuery(request.Query))
            searchTerm = FacilityTextSearch.Normalize(request.Query!);

        var paid = context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.ApprovalStatus == ApprovalStatusEnum.Verified
                        && f.Latitude != null
                        && f.Longitude != null);

        if (searchTerm is not null)
        {
            var term = searchTerm;
            paid = paid.Where(f => f.Name.ToLower().Replace(" ", "").Contains(term)
                                   || f.Address.ToLower().Replace(" ", "").Contains(term));
        }

        paid = request.VehicleType switch
        {
            VehicleTypeEnum.TwoWheeler => paid.Where(f => f.TwoWheelerOccupancy > 0),
            VehicleTypeEnum.FourWheeler => paid.Where(f => f.FourWheelerOccupancy > 0),
            _ => paid
        };

        var paidRows = await paid
            .Select(f => new
            {
                f.Id,
                f.Name,
                f.Address,
                f.Latitude,
                f.Longitude,
                f.ApprovalStatus,
                f.AverageRating,
                f.RatingCount,
                f.TwoWheelerOccupancy,
                f.FourWheelerOccupancy,
                FirstImageUrl = f.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(i => i.Url)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        var facilities = paidRows
            .Select(f => new FacilityLocationResponse(
                f.Id,
                f.Name,
                f.Address,
                f.Latitude,
                f.Longitude,
                f.ApprovalStatus,
                f.ApprovalStatus.ToDescription(),
                f.AverageRating,
                f.RatingCount,
                imageUrls.Resolve(f.FirstImageUrl),
                false,
                f.TwoWheelerOccupancy,
                f.FourWheelerOccupancy))
            .ToList();

        if (request.IncludeFree)
        {
            var free = context.FreeParkingFacilities
                .AsNoTracking()
                .Where(f => f.IsActive && !f.IsDeleted);

            if (searchTerm is not null)
            {
                var term = searchTerm;
                free = free.Where(f => f.Name.ToLower().Replace(" ", "").Contains(term)
                                       || f.Address.ToLower().Replace(" ", "").Contains(term));
            }

            if (request.VehicleType == VehicleTypeEnum.TwoWheeler)
                free = free.Where(f => f.TwoWheelerOccupancy == null || f.TwoWheelerOccupancy > 0);
            else if (request.VehicleType == VehicleTypeEnum.FourWheeler)
                free = free.Where(f => f.FourWheelerOccupancy == null || f.FourWheelerOccupancy > 0);

            var freeRows = await free
                .Select(f => new
                {
                    f.Id,
                    f.Name,
                    f.Address,
                    f.Latitude,
                    f.Longitude,
                    f.TwoWheelerOccupancy,
                    f.FourWheelerOccupancy,
                    FirstImageUrl = f.Images
                        .OrderBy(i => i.SortOrder)
                        .Select(i => i.Url)
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            facilities.AddRange(freeRows.Select(f => new FacilityLocationResponse(
                f.Id,
                f.Name,
                f.Address,
                f.Latitude,
                f.Longitude,
                ApprovalStatusEnum.Verified,
                ApprovalStatusEnum.Verified.ToDescription(),
                0d,
                0,
                imageUrls.Resolve(f.FirstImageUrl),
                true,
                f.TwoWheelerOccupancy ?? 0,
                f.FourWheelerOccupancy ?? 0)));
        }

        return Result<GetAllFacilityLocationsResponse>.Success(
            new GetAllFacilityLocationsResponse(
                facilities
                    .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(f => f.Id)
                    .ToList()));
    }
}

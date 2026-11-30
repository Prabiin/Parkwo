using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetParkingFacilities;

public sealed record GetParkingFacilitiesQuery(ApprovalStatusEnum? ApprovalStatus)
    : IRequestResult<GetParkingFacilitiesQuery, GetParkingFacilitiesResponse>;

public sealed class GetParkingFacilitiesQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetParkingFacilitiesQuery, GetParkingFacilitiesResponse>
{
    public async Task<Result<GetParkingFacilitiesResponse>> Handle(
        GetParkingFacilitiesQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetParkingFacilitiesResponse>.Failure("Unauthorized.", 401);

        var query = context.ParkingFacilities.AsNoTracking();

        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetParkingFacilitiesResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(f => f.ProviderId == scope.CustomerProviderId);
        }

        if (request.ApprovalStatus.HasValue)
        {
            var approvalStatus = request.ApprovalStatus.Value;
            query = query.Where(f => f.ApprovalStatus == approvalStatus);
        }

        var facilities = await query
            .Select(f => new
            {
                f.Id,
                f.ProviderId,
                f.Name,
                f.Description,
                f.Address,
                f.Latitude,
                f.Longitude,
                f.ApprovalStatus,
                f.CreatedAtUtc,
                ProviderOwnerName = f.Provider!.OwnerUserId != null
                    ? f.Provider.OwnerUser!.FullName
                    : (f.Provider.OwnerOrganization != null ? f.Provider.OwnerOrganization.Name : null),
                ProviderOwnerContactNumber = f.Provider!.OwnerUserId != null
                    ? f.Provider.OwnerUser!.PhoneNumber
                    : (f.Provider.OwnerOrganization != null ? f.Provider.OwnerOrganization.ContactNumber : null),
                ImageCount = f.Images.Count,
                f.AverageRating,
                f.RatingCount,
                f.HasMarkedParkingLot,
                f.RejectionReason,
                f.TwoWheelerOccupancy,
                f.FourWheelerOccupancy,
                f.LandAreaSqM,
                HasPendingCapacityChange = f.PendingTwoWheelerOccupancy != null
                    || f.PendingFourWheelerOccupancy != null
                    || f.PendingLandAreaSqM != null
            })
            .OrderByDescending(f => f.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var items = facilities
            .Select(f => new BackOfficeParkingFacilityItemResponse(
                f.Id,
                f.ProviderId,
                f.Name,
                f.Description,
                f.Address,
                f.Latitude,
                f.Longitude,
                f.ApprovalStatus,
                f.ApprovalStatus.ToDescription(),
                f.CreatedAtUtc,
                f.ProviderOwnerName,
                f.ProviderOwnerContactNumber,
                f.TwoWheelerOccupancy,
                f.FourWheelerOccupancy,
                f.LandAreaSqM,
                f.HasPendingCapacityChange,
                f.ImageCount,
                f.AverageRating,
                f.RatingCount,
                f.HasMarkedParkingLot,
                f.RejectionReason))
            .ToList();

        return Result<GetParkingFacilitiesResponse>.Success(
            new GetParkingFacilitiesResponse(items));
    }
}
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetParkingProviders;

public sealed record GetParkingProvidersQuery()
    : IRequestResult<GetParkingProvidersQuery, GetParkingProvidersResponse>;

public sealed class GetParkingProvidersQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetParkingProvidersQuery, GetParkingProvidersResponse>
{
    public async Task<Result<GetParkingProvidersResponse>> Handle(
        GetParkingProvidersQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetParkingProvidersResponse>();
        var providerId = scope.Value!.ProviderId;

        // A client sees only their own provider.
        var providers = await context.ParkingProviders
            .AsNoTracking()
            .Where(p => providerId == null || p.Id == providerId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new
            {
                p.Id,
                p.ProviderType,
                p.CreatedAtUtc,
                p.OwnerUserId,
                p.OwnerOrganizationId,
                OwnerName = p.OwnerUserId != null
                    ? p.OwnerUser!.FullName
                    : (p.OwnerOrganization != null ? p.OwnerOrganization.Name : null),
                OwnerContactNumber = p.OwnerUserId != null
                    ? p.OwnerUser!.PhoneNumber
                    : (p.OwnerOrganization != null ? p.OwnerOrganization.ContactNumber : null),
                OwnerEmail = p.OwnerUser != null ? p.OwnerUser.Email : null
            })
            .ToListAsync(cancellationToken);

        var items = providers
            .Select(p => new ParkingProviderItemResponse(
                p.Id,
                p.ProviderType,
                p.ProviderType.ToDescription(),
                p.CreatedAtUtc,
                p.OwnerUserId,
                p.OwnerOrganizationId,
                p.OwnerName,
                p.OwnerContactNumber,
                p.OwnerEmail))
            .ToList();

        return Result<GetParkingProvidersResponse>.Success(
            new GetParkingProvidersResponse(items));
    }
}
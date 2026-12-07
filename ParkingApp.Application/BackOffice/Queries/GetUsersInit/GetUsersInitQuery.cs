using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Common.Models;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetUsersInit;

public sealed record BackOfficeUserClientOption(Guid Id, string Name);

public sealed record GetUsersInitResponse(
    IReadOnlyList<ListModel<BackOfficeAccountTypeEnum>> AccountTypes,
    IReadOnlyList<BackOfficeUserClientOption> Clients);

public sealed record GetUsersInitQuery : IRequestResult<GetUsersInitQuery, GetUsersInitResponse>;

public sealed class GetUsersInitQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetUsersInitQuery, GetUsersInitResponse>
{
    public async Task<Result<GetUsersInitResponse>> Handle(
        GetUsersInitQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetUsersInitResponse>();
        var providerId = scope.Value!.ProviderId;

        // A client can only add client users of their own provider.
        var clients = await context.ParkingProviders
            .AsNoTracking()
            .Where(p => providerId == null || p.Id == providerId)
            .Select(p => new
            {
                p.Id,
                Name = p.OwnerUserId != null
                    ? p.OwnerUser!.FullName
                    : p.OwnerOrganization != null ? p.OwnerOrganization.Name : "Provider"
            })
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return Result<GetUsersInitResponse>.Success(new GetUsersInitResponse(
            ListModel<BackOfficeAccountTypeEnum>.FromEnum()
                .Where(t => providerId == null || t.Code == ((int)BackOfficeAccountTypeEnum.ClientUser).ToString())
                .ToList(),
            clients.Select(c => new BackOfficeUserClientOption(c.Id, c.Name ?? "Provider")).ToList()));
    }
}

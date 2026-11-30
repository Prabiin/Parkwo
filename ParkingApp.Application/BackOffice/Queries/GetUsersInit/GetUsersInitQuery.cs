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

public sealed class GetUsersInitQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetUsersInitQuery, GetUsersInitResponse>
{
    public async Task<Result<GetUsersInitResponse>> Handle(
        GetUsersInitQuery request,
        CancellationToken cancellationToken = default)
    {
        var clients = await context.ParkingProviders
            .AsNoTracking()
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
            ListModel<BackOfficeAccountTypeEnum>.FromEnum(),
            clients.Select(c => new BackOfficeUserClientOption(c.Id, c.Name ?? "Provider")).ToList()));
    }
}

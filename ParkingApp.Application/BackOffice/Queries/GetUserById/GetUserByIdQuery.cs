using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.BackOffice.Role;

namespace ParkingApp.Application.BackOffice.Queries.GetUserById;

public sealed record GetUserByIdQuery(Guid UserId)
    : IRequestResult<GetUserByIdQuery, GetUserByIdResponse>;

public sealed class GetUserByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetUserByIdQuery, GetUserByIdResponse>
{
    public async Task<Result<GetUserByIdResponse>> Handle(
        GetUserByIdQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetUserByIdResponse>();
        var providerId = scope.Value!.ProviderId;

        var user = await context.BackOfficeUsers
            .Where(u => providerId == null || u.CustomerProviderId == providerId)
            .AsNoTracking()
            .Include(u => u.UserRole)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == request.UserId, cancellationToken);

        if (user is null)
            return Result<GetUserByIdResponse>.Failure("User not found.", 404);

        UserRoleResponse? role = null;
        if (user.UserRole?.Role != null)
        {
            role = new UserRoleResponse(
                user.UserRole.Role.Id,
                user.UserRole.Role.Name,
                user.UserRole.Role.IsSystem);
        }

        return Result<GetUserByIdResponse>.Success(
            new GetUserByIdResponse(
                user.Id,
                user.UserName,
                user.FullName,
                user.Email,
                user.AccountType,
                user.CustomerProviderId,
                user.IsActive,
                user.MustChangePassword,
                user.LastLoginAtUtc,
                user.CreatedAtUtc,
                user.UpdatedAtUtc,
                role));
    }
}
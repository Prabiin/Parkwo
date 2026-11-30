using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice;

public sealed record BackOfficeUserScope(Guid UserId, BackOfficeAccountTypeEnum AccountType, Guid? CustomerProviderId);

public static class BackOfficeUserScopeLoader
{
    public static async Task<BackOfficeUserScope?> GetAsync(
        IApplicationDbContext context, Guid? userId, CancellationToken cancellationToken)
    {
        if (userId is null) return null;
        return await context.BackOfficeUsers
            .AsNoTracking()
            .Where(u => u.Id == userId && !u.IsDeleted)
            .Select(u => new BackOfficeUserScope(u.Id, u.AccountType, u.CustomerProviderId))
            .FirstOrDefaultAsync(cancellationToken);
    }
}

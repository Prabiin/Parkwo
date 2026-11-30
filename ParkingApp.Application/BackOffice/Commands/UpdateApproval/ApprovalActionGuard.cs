using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.UpdateApproval;

internal static class ApprovalActionGuard
{
    public static async Task<bool> CanApproveAsync(IApplicationDbContext context, Guid? userId, string menuKey, CancellationToken cancellationToken)
        => await HasActionAsync(context, userId, menuKey, "Approve", cancellationToken);

    public static async Task<bool> CanDeclineAsync(IApplicationDbContext context, Guid? userId, string menuKey, CancellationToken cancellationToken)
        => await HasActionAsync(context, userId, menuKey, "Decline", cancellationToken);

    private static async Task<bool> HasActionAsync(IApplicationDbContext context, Guid? userId, string menuKey, string actionKey, CancellationToken cancellationToken)
    {
        if (userId is null) return false;

        var role = await context.BackOfficeRoles
            .AsNoTracking()
            .Where(r => r.IsActive && !r.IsDeleted && r.UserRoles.Any(ur => ur.UserId == userId && ur.User != null && !ur.User.IsDeleted))
            .Select(r => new { r.Name, r.Id })
            .FirstOrDefaultAsync(cancellationToken);

        if (role is null) return false;
        if (role.Name == "SuperAdmin") return true;

        return await context.BackOfficeRoleMenuActions
            .AsNoTracking()
            .AnyAsync(r => r.RoleId == role.Id
                           && r.MenuAction != null
                           && r.MenuAction.IsActive
                           && r.MenuAction.MenuKey == menuKey
                           && r.MenuAction.ActionKey == actionKey, cancellationToken);
    }
}

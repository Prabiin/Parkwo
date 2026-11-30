using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice;

public static class BackOfficeClientPermissionGuard
{
    private static readonly HashSet<string> ClientAllowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "Dashboard:View",
        "Facilities:List", "Facilities:View",
        "Bookings:List", "Bookings:View",
        "Payments:List", "Payments:View",
        "OverstayPayments:List", "OverstayPayments:View",
        "Reviews:List", "Reviews:View",
        "Withdrawals:List", "Withdrawals:View"
    };

    public static async Task<Result<Unit>?> ValidateRoleForAccountAsync(
        IApplicationDbContext context,
        Guid roleId,
        BackOfficeAccountTypeEnum accountType,
        CancellationToken cancellationToken)
    {
        if (accountType != BackOfficeAccountTypeEnum.ClientUser)
            return null;

        var disallowed = await context.BackOfficeRoleMenuActions
            .AsNoTracking()
            .Where(r => r.RoleId == roleId
                        && r.MenuAction != null
                        && r.MenuAction.IsActive)
            .Select(r => r.MenuAction!.MenuKey + ":" + r.MenuAction.ActionKey)
            .Distinct()
            .ToListAsync(cancellationToken);

        var bad = disallowed.Where(p => !ClientAllowed.Contains(p)).Take(10).ToList();
        if (bad.Count == 0)
            return null;

        return Result<Unit>.Failure(
            $"Client users cannot be assigned internal permissions: {string.Join(", ", bad)}.", 400);
    }
}

using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice;

/// <summary>
/// Who is using the BackOffice and how far they can see. Parkwo staff see and
/// manage everything; a client user sees and manages only what belongs to
/// their own parking provider — never another provider's data, whatever
/// menus their role grants.
/// </summary>
public sealed record BackOfficeUserScope(Guid UserId, BackOfficeAccountTypeEnum AccountType, Guid? CustomerProviderId)
{
    public bool IsClient => AccountType == BackOfficeAccountTypeEnum.ClientUser;

    /// <summary>
    /// The provider every query must be limited to, or null for Parkwo staff
    /// (no limit). Use as <c>.Where(x =&gt; providerId == null || x.ProviderId == providerId)</c>.
    /// </summary>
    public Guid? ProviderId => IsClient ? CustomerProviderId : null;

    /// <summary>Whether a record of this provider is visible to this user.</summary>
    public bool CanSee(Guid? providerId) => !IsClient || (providerId is not null && providerId == CustomerProviderId);
}

public static class BackOfficeUserScopeLoader
{
    /// <summary>What a client user is told for anything of another provider: it does not exist for them.</summary>
    public const string NotFound = "Not found.";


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

    /// <summary>
    /// The caller's scope, or the failure to return: 401 without a live
    /// BackOffice user, 403 for a client user not linked to a provider.
    /// </summary>
    public static async Task<Result<BackOfficeUserScope>> ResolveAsync(
        IApplicationDbContext context, ICurrentUserService currentUser, CancellationToken cancellationToken)
    {
        var scope = await GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<BackOfficeUserScope>.Failure("Unauthorized.", 401);

        if (scope.IsClient && scope.CustomerProviderId is null)
            return Result<BackOfficeUserScope>.Failure("Client account is not linked to a provider.", 403);

        return Result<BackOfficeUserScope>.Success(scope);
    }

    /// <summary>Carries a scope failure over to the handler's own result type.</summary>
    public static Result<T> Fail<T>(this Result<BackOfficeUserScope> scope)
        => Result<T>.Failure(scope.Error!, scope.StatusCode);
}

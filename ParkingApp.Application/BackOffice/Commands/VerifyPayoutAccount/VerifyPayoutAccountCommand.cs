using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.BackOffice.Commands.VerifyPayoutAccount;

/// <summary>
/// BackOffice confirms a provider's payout account belongs to the owner (name
/// match, a test credit, or a bank letter). Withdrawals cannot be requested
/// or approved until this is done, and any later change of account undoes it.
/// </summary>
public sealed record VerifyPayoutAccountCommand(Guid ProviderId)
    : IRequestResult<VerifyPayoutAccountCommand, Unit>;

public sealed class VerifyPayoutAccountCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter,
    INotificationWriter notifications)
    : IRequestResultHandler<VerifyPayoutAccountCommand, Unit>
{
    public async Task<Result<Unit>> Handle(VerifyPayoutAccountCommand request, CancellationToken cancellationToken = default)
    {
        // A client acts only on their own provider's records.
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var provider = await context.ParkingProviders
            .Where(p => providerId == null || p.Id == providerId)
            .FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken);

        if (provider is null)
            return Result<Unit>.Failure("Parking provider not found.", 404);

        if (!provider.HasPayoutAccount)
            return Result<Unit>.Failure("This provider has not added a payout account yet.", 409);

        provider.MarkPayoutAccountVerified(DateTimeOffset.UtcNow);

        await auditWriter.RecordAsync(
            "VerifyPayoutAccount", "ParkingProvider", provider.Id,
            $"Verified payout account at {provider.PayoutBankName} ending {provider.PayoutAccountNumber![^Math.Min(4, provider.PayoutAccountNumber.Length)..]}.",
            cancellationToken);

        await notifications.ToProviderOwnerAsync(provider.Id,
            NotificationMessages.PayoutAccountVerified(provider.Id), cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        return Result<Unit>.Success(Unit.Value);
    }
}

using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutAccount;

/// <summary>
/// Adds or changes the bank account a provider is paid into. Only the owner
/// may do it (not org admins), and a changed account goes back to unverified
/// until BackOffice checks it, so payouts pause rather than go astray.
/// </summary>
public sealed record UpdatePayoutAccountCommand(Guid ProviderId, PayoutAccountInput PayoutAccount)
    : IRequestResult<UpdatePayoutAccountCommand, Unit>;

public sealed class UpdatePayoutAccountCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<UpdatePayoutAccountCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdatePayoutAccountCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        var provider = await context.ParkingProviders
            .FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken);

        if (provider is null)
            return Result<Unit>.Failure("Parking provider not found.", 404);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, provider.Id, cancellationToken))
            return Result<Unit>.Failure("Only the owner can change the payout account.", 403);

        provider.SetPayoutAccount(
            request.PayoutAccount.BankName,
            request.PayoutAccount.BranchName,
            request.PayoutAccount.AccountName,
            PayoutAccountInputValidator.Normalize(request.PayoutAccount.AccountNumber));
        provider.UpdatedAtUtc = DateTimeOffset.UtcNow;
        provider.UpdatedBy = userId;

        await context.SaveChangesAsync(cancellationToken);
        return Result<Unit>.Success(Unit.Value);
    }
}

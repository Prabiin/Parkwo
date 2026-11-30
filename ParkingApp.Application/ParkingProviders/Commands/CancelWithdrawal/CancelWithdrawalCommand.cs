using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Commands.CancelWithdrawal;

/// <summary>
/// The owner takes back a request BackOffice has not reviewed yet. Once it is
/// approved it is in the payout pipeline and can only be failed by BackOffice.
/// </summary>
public sealed record CancelWithdrawalCommand(Guid ProviderId, Guid WithdrawalId)
    : IRequestResult<CancelWithdrawalCommand, Unit>;

public sealed class CancelWithdrawalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<CancelWithdrawalCommand, Unit>
{
    public async Task<Result<Unit>> Handle(CancelWithdrawalCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, request.ProviderId, cancellationToken))
            return Result<Unit>.Failure("Only the owner can cancel a withdrawal.", 403);

        var withdrawal = await context.WithdrawalRequests
            .FirstOrDefaultAsync(w => w.Id == request.WithdrawalId && w.ProviderId == request.ProviderId, cancellationToken);

        if (withdrawal is null)
            return Result<Unit>.Failure("Withdrawal not found.", 404);

        if (withdrawal.Status != WithdrawalStatusEnum.Requested)
            return Result<Unit>.Failure(
                $"This withdrawal is {withdrawal.Status.ToDescription().ToLowerInvariant()} and can no longer be cancelled.", 409);

        withdrawal.Cancel(DateTimeOffset.UtcNow);
        notifications.ToUser(userId.Value, NotificationMessages.WithdrawalCancelled(withdrawal));

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<Unit>.Failure("This withdrawal was just reviewed. Refresh and try again.", 409);
        }

        return Result<Unit>.Success(Unit.Value);
    }
}

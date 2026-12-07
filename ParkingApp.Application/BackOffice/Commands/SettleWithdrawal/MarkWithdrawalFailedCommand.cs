using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.SettleWithdrawal;

/// <summary>
/// The transfer did not go through (wrong account, bank returned it). The
/// earnings go back to the owner's balance so they can fix the account and
/// request again.
/// </summary>
public sealed record MarkWithdrawalFailedCommand(Guid WithdrawalId, string Reason)
    : IRequestResult<MarkWithdrawalFailedCommand, Unit>;

public sealed class MarkWithdrawalFailedCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter,
    INotificationWriter notifications)
    : IRequestResultHandler<MarkWithdrawalFailedCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkWithdrawalFailedCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        // A client acts only on their own provider's records.
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var withdrawal = await context.WithdrawalRequests
            .Where(w => providerId == null || w.ProviderId == providerId)
            .FirstOrDefaultAsync(w => w.Id == request.WithdrawalId, cancellationToken);

        if (withdrawal is null)
            return Result<Unit>.Failure("Withdrawal not found.", 404);

        if (withdrawal.Status is not (WithdrawalStatusEnum.Processing or WithdrawalStatusEnum.SentToBank))
            return Result<Unit>.Failure($"Only a withdrawal at the bank can be marked failed; this one is {withdrawal.Status}.", 409);

        withdrawal.MarkFailed(userId.Value, request.Reason, DateTimeOffset.UtcNow);
        await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
            NotificationMessages.WithdrawalFailed(withdrawal, request.Reason), cancellationToken);

        await auditWriter.RecordAsync(
            "MarkFailed", "WithdrawalRequest", withdrawal.Id,
            $"Marked failed: {request.Reason.Trim()}",
            cancellationToken);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<Unit>.Failure("This withdrawal was changed by someone else. Refresh and try again.", 409);
        }

        return Result<Unit>.Success(Unit.Value);
    }
}

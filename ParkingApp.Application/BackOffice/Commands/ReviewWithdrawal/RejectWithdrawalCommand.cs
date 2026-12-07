using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.ReviewWithdrawal;

/// <summary>
/// BackOffice rejects a Requested withdrawal. The earnings go back to the
/// owner's balance, the Withdraw button re-enables, and the owner sees the reason.
/// </summary>
public sealed record RejectWithdrawalCommand(Guid WithdrawalId, string Reason)
    : IRequestResult<RejectWithdrawalCommand, Unit>;

public sealed class RejectWithdrawalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter,
    INotificationWriter notifications)
    : IRequestResultHandler<RejectWithdrawalCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RejectWithdrawalCommand request, CancellationToken cancellationToken = default)
    {
        var reviewerId = currentUser.UserId;
        if (reviewerId is null)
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

        if (!await ParkingApp.Application.BackOffice.Commands.UpdateApproval.ApprovalActionGuard.CanDeclineAsync(context, currentUser.UserId, "Withdrawals", cancellationToken))
            return Result<Unit>.Failure("Decline permission required.", 403);

        if (withdrawal.Status != WithdrawalStatusEnum.Requested)
            return Result<Unit>.Failure($"Only a requested withdrawal can be rejected; this one is {withdrawal.Status}.", 409);

        withdrawal.Reject(reviewerId.Value, request.Reason, DateTimeOffset.UtcNow);
        await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
            NotificationMessages.WithdrawalRejected(withdrawal, request.Reason), cancellationToken);

        await auditWriter.RecordAsync(
            "Reject", "WithdrawalRequest", withdrawal.Id,
            $"Rejected withdrawal for provider {withdrawal.ProviderId}: {request.Reason.Trim()}",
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

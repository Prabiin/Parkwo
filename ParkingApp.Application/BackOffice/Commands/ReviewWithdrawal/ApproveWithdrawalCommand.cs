using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.ParkingProviders.Earnings;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.ReviewWithdrawal;

/// <summary>
/// BackOffice approves a Requested withdrawal after checking the owner and the
/// amount. The hourly job then hands it to the bank. Refused when the payout
/// account is unverified, has changed since the request, or the window's
/// earnings no longer match the requested amount — reject those instead.
/// </summary>
public sealed record ApproveWithdrawalCommand(Guid WithdrawalId, string? Note)
    : IRequestResult<ApproveWithdrawalCommand, Unit>;

public sealed class ApproveWithdrawalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter,
    INotificationWriter notifications)
    : IRequestResultHandler<ApproveWithdrawalCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ApproveWithdrawalCommand request, CancellationToken cancellationToken = default)
    {
        var reviewerId = currentUser.UserId;
        if (reviewerId is null)
            return Result<Unit>.Failure("Authentication required.", 401);

        // A client acts only on their own provider's records.
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var withdrawal = await context.WithdrawalRequests
            .Include(w => w.Provider)
            .Where(w => providerId == null || w.ProviderId == providerId)
            .FirstOrDefaultAsync(w => w.Id == request.WithdrawalId, cancellationToken);

        if (withdrawal is null)
            return Result<Unit>.Failure("Withdrawal not found.", 404);

        if (!await ParkingApp.Application.BackOffice.Commands.UpdateApproval.ApprovalActionGuard.CanApproveAsync(context, currentUser.UserId, "Withdrawals", cancellationToken))
            return Result<Unit>.Failure("Approve permission required.", 403);

        if (withdrawal.Status != WithdrawalStatusEnum.Requested)
            return Result<Unit>.Failure($"Only a requested withdrawal can be approved; this one is {withdrawal.Status}.", 409);

        var provider = withdrawal.Provider!;

        if (provider.PayoutAccountVerifiedAtUtc is null)
            return Result<Unit>.Failure("Verify the provider's payout account before approving.", 409);

        if (provider.PayoutAccountNumber != withdrawal.AccountNumber
            || provider.PayoutBankName != withdrawal.BankName
            || provider.PayoutAccountName != withdrawal.AccountName)
            return Result<Unit>.Failure(
                "The provider changed their payout account after requesting. Reject this request so they can request again.", 409);

        var recomputed = await ProviderEarnings.ComputeAsync(
            context, withdrawal.ProviderId, withdrawal.EarningsFromUtc, withdrawal.EarningsUntilUtc, cancellationToken);

        if (recomputed.EarningsNpr != withdrawal.EarningsNpr)
            return Result<Unit>.Failure(
                $"Earnings for this window are now NPR {recomputed.EarningsNpr:0.##}, not NPR {withdrawal.EarningsNpr:0.##}. Reject so the owner can request the correct amount.", 409);

        withdrawal.Approve(reviewerId.Value, request.Note, DateTimeOffset.UtcNow);
        await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
            NotificationMessages.WithdrawalApproved(withdrawal), cancellationToken);

        await auditWriter.RecordAsync(
            "Approve", "WithdrawalRequest", withdrawal.Id,
            $"Approved withdrawal of NPR {withdrawal.NetPayoutNpr:0.##} for provider {withdrawal.ProviderId}.",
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

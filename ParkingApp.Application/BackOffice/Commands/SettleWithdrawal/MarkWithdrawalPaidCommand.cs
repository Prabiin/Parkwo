using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.SettleWithdrawal;

/// <summary>
/// Finance confirms the money reached the owner (after doing or checking the
/// transfer in the bank portal). Only for a request the job already sent to
/// the bank. The job emails the owner their receipt on its next run.
/// </summary>
public sealed record MarkWithdrawalPaidCommand(Guid WithdrawalId, string? BankReference)
    : IRequestResult<MarkWithdrawalPaidCommand, Unit>;

public sealed class MarkWithdrawalPaidCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter,
    INotificationWriter notifications)
    : IRequestResultHandler<MarkWithdrawalPaidCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkWithdrawalPaidCommand request, CancellationToken cancellationToken = default)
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

        if (withdrawal.Status != WithdrawalStatusEnum.SentToBank)
            return Result<Unit>.Failure($"Only a withdrawal sent to the bank can be marked paid; this one is {withdrawal.Status}.", 409);

        withdrawal.MarkPaid(userId.Value, request.BankReference, DateTimeOffset.UtcNow);
        await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
            NotificationMessages.WithdrawalPaid(withdrawal), cancellationToken);

        await auditWriter.RecordAsync(
            "MarkPaid", "WithdrawalRequest", withdrawal.Id,
            $"Marked paid NPR {withdrawal.NetPayoutNpr:0.##} (bank ref {withdrawal.BankReference}).",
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

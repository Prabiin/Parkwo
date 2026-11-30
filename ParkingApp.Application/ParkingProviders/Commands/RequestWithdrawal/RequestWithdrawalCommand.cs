using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Notifications;
using ParkingApp.Application.ParkingProviders.Earnings;
using ParkingApp.Domain;

namespace ParkingApp.Application.ParkingProviders.Commands.RequestWithdrawal;

/// <summary>
/// The Withdraw button. Saves a <see cref="WithdrawalRequest"/> in status
/// Requested for the whole withdrawable balance; it does not move money. The
/// amount is computed here, never taken from the app. BackOffice reviews it,
/// and the hourly job hands approved requests to the bank.
/// </summary>
public sealed record RequestWithdrawalCommand(Guid ProviderId)
    : IRequestResult<RequestWithdrawalCommand, Guid>;

public sealed class RequestWithdrawalCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IOptions<PayoutSettings> payoutSettings,
    INotificationWriter notifications)
    : IRequestResultHandler<RequestWithdrawalCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RequestWithdrawalCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Guid>.Failure("Authentication required.", 401);

        var provider = await context.ParkingProviders
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken);

        if (provider is null)
            return Result<Guid>.Failure("Parking provider not found.", 404);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, provider.Id, cancellationToken))
            return Result<Guid>.Failure("Only the owner can withdraw earnings.", 403);

        var now = DateTimeOffset.UtcNow;
        var e = await WithdrawalEligibility.EvaluateAsync(context, provider, payoutSettings.Value, now, cancellationToken);

        if (!e.CanWithdraw)
            return Result<Guid>.Failure(e.CannotWithdrawReason ?? "Withdrawal is not available.", 409);

        var withdrawal = WithdrawalRequest.Create(
            provider.Id,
            userId.Value,
            e.EarningsFromUtc,
            e.EarningsUntilUtc,
            e.Available.BookingRevenueNpr,
            e.Available.OverstayRevenueNpr,
            e.Available.PlatformFeeNpr,
            e.Available.EarningsNpr,
            e.TransferFeeNpr,
            e.Available.PaidBookings,
            provider.PayoutBankName!,
            provider.PayoutBranchName,
            provider.PayoutAccountName!,
            provider.PayoutAccountNumber!,
            now);

        context.WithdrawalRequests.Add(withdrawal);
        notifications.ToUser(userId.Value, NotificationMessages.WithdrawalRequested(withdrawal));

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two taps at once: the one-open-request index let only the first in.
            return Result<Guid>.Failure("A withdrawal request is already in progress.", 409);
        }

        return Result<Guid>.Success(withdrawal.Id);
    }
}

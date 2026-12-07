using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.ParkingProviders.Earnings;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetWithdrawalById;

/// <summary>
/// Everything a BackOffice reviewer needs to validate one request: the owner,
/// the full bank details (masked everywhere else), the snapshotted breakdown,
/// and the same window's earnings recomputed now — if they differ (a refund
/// since, say), <c>AmountMatches</c> is false and the reviewer should reject
/// so the owner re-requests at the correct amount.
/// </summary>
public sealed record GetWithdrawalByIdQuery(Guid WithdrawalId)
    : IRequestResult<GetWithdrawalByIdQuery, GetWithdrawalByIdResponse>;

public sealed class GetWithdrawalByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetWithdrawalByIdQuery, GetWithdrawalByIdResponse>
{
    public async Task<Result<GetWithdrawalByIdResponse>> Handle(
        GetWithdrawalByIdQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetWithdrawalByIdResponse>();
        var providerId = scope.Value!.ProviderId;

        var w = await context.WithdrawalRequests
            .AsNoTracking()
            .Where(x => providerId == null || x.ProviderId == providerId)
            .Include(x => x.Provider!).ThenInclude(p => p.OwnerUser)
            .Include(x => x.Provider!).ThenInclude(p => p.OwnerOrganization)
            .FirstOrDefaultAsync(x => x.Id == request.WithdrawalId, cancellationToken);

        if (w is null)
            return Result<GetWithdrawalByIdResponse>.Failure("Withdrawal not found.", 404);

        var provider = w.Provider!;
        var recomputed = await ProviderEarnings.ComputeAsync(
            context, w.ProviderId, w.EarningsFromUtc, w.EarningsUntilUtc, cancellationToken);

        var accountUnchanged = provider.PayoutAccountNumber == w.AccountNumber
                               && provider.PayoutBankName == w.BankName
                               && provider.PayoutAccountName == w.AccountName;

        return Result<GetWithdrawalByIdResponse>.Success(new GetWithdrawalByIdResponse(
            w.Id,
            w.Status,
            w.Status.ToDescription(),
            w.ProviderId,
            provider.ProviderType.ToDescription(),
            provider.OwnerUser?.FullName ?? provider.OwnerOrganization?.Name,
            provider.OwnerUser?.PhoneNumber,
            provider.OwnerUser?.Email,
            w.EarningsFromUtc,
            w.EarningsUntilUtc,
            w.BookingRevenueNpr,
            w.OverstayRevenueNpr,
            w.PlatformFeeNpr,
            w.EarningsNpr,
            w.TransferFeeNpr,
            w.NetPayoutNpr,
            w.PaidBookings,
            recomputed.EarningsNpr,
            recomputed.EarningsNpr == w.EarningsNpr,
            w.BankName,
            w.BranchName,
            w.AccountName,
            w.AccountNumber,
            provider.PayoutAccountVerifiedAtUtc is not null,
            accountUnchanged,
            w.RequestedAtUtc,
            w.ReviewedAtUtc,
            w.ReviewNote,
            w.ProcessingStartedAtUtc,
            w.SentToBankAtUtc,
            w.BankReference,
            w.CompletedAtUtc,
            w.FailureReason,
            w.ReceiptSentAtUtc));
    }
}

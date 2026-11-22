using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Queries.GetProviderWithdrawals;

/// <summary>The owner's withdrawal history, newest first, with each one's earnings breakdown.</summary>
public sealed record GetProviderWithdrawalsQuery(Guid ProviderId)
    : IRequestResult<GetProviderWithdrawalsQuery, GetProviderWithdrawalsResponse>;

public sealed class GetProviderWithdrawalsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetProviderWithdrawalsQuery, GetProviderWithdrawalsResponse>
{
    public async Task<Result<GetProviderWithdrawalsResponse>> Handle(
        GetProviderWithdrawalsQuery request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<GetProviderWithdrawalsResponse>.Failure("Authentication required.", 401);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, request.ProviderId, cancellationToken))
            return Result<GetProviderWithdrawalsResponse>.Failure("Only the owner can view withdrawals.", 403);

        var rows = await context.WithdrawalRequests
            .AsNoTracking()
            .Where(w => w.ProviderId == request.ProviderId)
            .OrderByDescending(w => w.RequestedAtUtc)
            .ToListAsync(cancellationToken);

        var items = rows.Select(w => new ProviderWithdrawalItemResponse(
                w.Id,
                w.Status,
                w.Status.ToDescription(),
                w.EarningsFromUtc,
                w.EarningsUntilUtc,
                w.BookingRevenueNpr,
                w.OverstayRevenueNpr,
                w.PlatformFeeNpr,
                w.EarningsNpr,
                w.TransferFeeNpr,
                w.NetPayoutNpr,
                w.PaidBookings,
                w.BankName,
                ParkingProvider.MaskAccountNumber(w.AccountNumber)!,
                w.RequestedAtUtc,
                w.ReviewedAtUtc,
                w.Status == WithdrawalStatusEnum.Rejected ? w.ReviewNote : null,
                w.SentToBankAtUtc,
                w.CompletedAtUtc,
                w.BankReference,
                w.FailureReason))
            .ToList();

        return Result<GetProviderWithdrawalsResponse>.Success(new GetProviderWithdrawalsResponse(items));
    }
}

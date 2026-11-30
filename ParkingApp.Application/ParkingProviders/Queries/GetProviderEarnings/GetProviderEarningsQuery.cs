using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.ParkingProviders.Earnings;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Queries.GetProviderEarnings;

/// <summary>
/// The owner's revenue page: withdrawable balance with its breakdown, earnings
/// still inside the current period, and the Withdraw button's state. The
/// button is disabled (<c>CanWithdraw</c> false) while a request is open.
/// </summary>
public sealed record GetProviderEarningsQuery(Guid ProviderId)
    : IRequestResult<GetProviderEarningsQuery, GetProviderEarningsResponse>;

public sealed class GetProviderEarningsQueryHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IOptions<PayoutSettings> payoutSettings)
    : IRequestResultHandler<GetProviderEarningsQuery, GetProviderEarningsResponse>
{
    public async Task<Result<GetProviderEarningsResponse>> Handle(
        GetProviderEarningsQuery request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<GetProviderEarningsResponse>.Failure("Authentication required.", 401);

        var provider = await context.ParkingProviders
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.ProviderId, cancellationToken);

        if (provider is null)
            return Result<GetProviderEarningsResponse>.Failure("Parking provider not found.", 404);

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, provider.Id, cancellationToken))
            return Result<GetProviderEarningsResponse>.Failure("Only the owner can view earnings.", 403);

        var settings = payoutSettings.Value;
        var e = await WithdrawalEligibility.EvaluateAsync(context, provider, settings, DateTimeOffset.UtcNow, cancellationToken);

        return Result<GetProviderEarningsResponse>.Success(new GetProviderEarningsResponse(
            provider.Id,
            provider.PayoutFrequency,
            provider.PayoutFrequency.ToDescription(),
            e.EarningsFromUtc,
            e.EarningsUntilUtc,
            LocalTime.Format(e.EarningsUntilUtc),
            e.Available.BookingRevenueNpr,
            e.Available.OverstayRevenueNpr,
            e.Available.PlatformFeeNpr,
            e.Available.EarningsNpr,
            e.Available.PaidBookings,
            e.TransferFeeNpr,
            e.NetPayoutNpr,
            e.PendingEarningsNpr,
            e.NextReleaseAtUtc,
            LocalTime.Format(e.NextReleaseAtUtc),
            settings.MinimumWithdrawalNpr,
            e.CanWithdraw,
            e.CannotWithdrawReason,
            e.OpenRequest is null
                ? null
                : new OpenWithdrawalResponse(
                    e.OpenRequest.Id,
                    e.OpenRequest.Status,
                    e.OpenRequest.Status.ToDescription(),
                    e.OpenRequest.NetPayoutNpr,
                    e.OpenRequest.RequestedAtUtc,
                    e.OpenRequest.Status == WithdrawalStatusEnum.Requested),
            e.Available.OnlineRevenueNpr,
            e.Available.CashRevenueNpr));
    }
}

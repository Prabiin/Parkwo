using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Queries.GetProviderEarnings;

/// <param name="EarningsFromUtc">Start of the withdrawable window (end of the last withdrawal); null if never withdrawn.</param>
/// <param name="EarningsUntilUtc">End of the withdrawable window: the last closed period, after the holding days.</param>
/// <param name="EarningsNpr">Withdrawable: bookings − platform fee + overstay.</param>
/// <param name="NetPayoutNpr">What would reach the bank: earnings − transfer fee.</param>
/// <param name="PendingEarningsNpr">Earned in the current, still-open period; withdrawable from <c>NextReleaseAtUtc</c>.</param>
/// <param name="CanWithdraw">Drives the Withdraw button. False while a request is open, below the minimum, or without a verified account.</param>
/// <param name="CannotWithdrawReason">Shown under the disabled button.</param>
public sealed record GetProviderEarningsResponse(
    Guid ProviderId,
    PayoutFrequencyEnum PayoutFrequency,
    string PayoutFrequencyDescription,
    DateTimeOffset? EarningsFromUtc,
    DateTimeOffset EarningsUntilUtc,
    string EarningsUntilLocal,
    decimal BookingRevenueNpr,
    decimal OverstayRevenueNpr,
    decimal PlatformFeeNpr,
    decimal EarningsNpr,
    int PaidBookings,
    decimal TransferFeeNpr,
    decimal NetPayoutNpr,
    decimal PendingEarningsNpr,
    DateTimeOffset NextReleaseAtUtc,
    string NextReleaseAtLocal,
    decimal MinimumWithdrawalNpr,
    bool CanWithdraw,
    string? CannotWithdrawReason,
    OpenWithdrawalResponse? OpenRequest,
    decimal OnlineRevenueNpr = 0m,
    decimal CashRevenueNpr = 0m);

/// <param name="CanCancel">True only while the request is still waiting for BackOffice review.</param>
public sealed record OpenWithdrawalResponse(
    Guid WithdrawalId,
    WithdrawalStatusEnum Status,
    string StatusDescription,
    decimal NetPayoutNpr,
    DateTimeOffset RequestedAtUtc,
    bool CanCancel);

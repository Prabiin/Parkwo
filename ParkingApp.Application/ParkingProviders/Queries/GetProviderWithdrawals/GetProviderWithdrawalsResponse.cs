using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Queries.GetProviderWithdrawals;

/// <param name="RejectionReason">Only set when BackOffice rejected the request.</param>
public sealed record ProviderWithdrawalItemResponse(
    Guid WithdrawalId,
    WithdrawalStatusEnum Status,
    string StatusDescription,
    DateTimeOffset? EarningsFromUtc,
    DateTimeOffset EarningsUntilUtc,
    decimal BookingRevenueNpr,
    decimal OverstayRevenueNpr,
    decimal PlatformFeeNpr,
    decimal EarningsNpr,
    decimal TransferFeeNpr,
    decimal NetPayoutNpr,
    int PaidBookings,
    string BankName,
    string MaskedAccountNumber,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? ReviewedAtUtc,
    string? RejectionReason,
    DateTimeOffset? SentToBankAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? BankReference,
    string? FailureReason);

public sealed record GetProviderWithdrawalsResponse(IReadOnlyList<ProviderWithdrawalItemResponse> Withdrawals);

using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetWithdrawalById;

/// <param name="RecomputedEarningsNpr">The same window's earnings computed from payments right now.</param>
/// <param name="AmountMatches">False if earnings for the window changed since the request (e.g. a refund).</param>
/// <param name="AccountNumber">Full number — BackOffice only; masked in every owner-facing response.</param>
/// <param name="AccountVerified">The provider's payout account has been verified by BackOffice.</param>
/// <param name="AccountUnchanged">The provider still has the same account this request was made for.</param>
public sealed record GetWithdrawalByIdResponse(
    Guid WithdrawalId,
    WithdrawalStatusEnum Status,
    string StatusDescription,
    Guid ProviderId,
    string ProviderType,
    string? OwnerName,
    string? OwnerPhone,
    string? OwnerEmail,
    DateTimeOffset? EarningsFromUtc,
    DateTimeOffset EarningsUntilUtc,
    decimal BookingRevenueNpr,
    decimal OverstayRevenueNpr,
    decimal PlatformFeeNpr,
    decimal EarningsNpr,
    decimal TransferFeeNpr,
    decimal NetPayoutNpr,
    int PaidBookings,
    decimal RecomputedEarningsNpr,
    bool AmountMatches,
    string BankName,
    string? BranchName,
    string AccountName,
    string AccountNumber,
    bool AccountVerified,
    bool AccountUnchanged,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote,
    DateTimeOffset? ProcessingStartedAtUtc,
    DateTimeOffset? SentToBankAtUtc,
    string? BankReference,
    DateTimeOffset? CompletedAtUtc,
    string? FailureReason,
    DateTimeOffset? ReceiptSentAtUtc);

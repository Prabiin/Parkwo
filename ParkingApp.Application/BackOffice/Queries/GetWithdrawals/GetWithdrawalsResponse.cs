using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetWithdrawals;

/// <param name="AccountVerified">
/// True when the provider's payout account is verified and is still the one
/// this request was made for. Only such requests can be approved.
/// </param>
public sealed record WithdrawalListItemResponse(
    Guid WithdrawalId,
    WithdrawalStatusEnum Status,
    string StatusDescription,
    Guid ProviderId,
    string? OwnerName,
    string? OwnerPhone,
    decimal EarningsNpr,
    decimal TransferFeeNpr,
    decimal NetPayoutNpr,
    string BankName,
    bool AccountVerified,
    DateTimeOffset RequestedAtUtc);

public sealed record GetWithdrawalsResponse(
    IReadOnlyList<WithdrawalListItemResponse> Withdrawals,
    int Page,
    int PageSize,
    int TotalCount);

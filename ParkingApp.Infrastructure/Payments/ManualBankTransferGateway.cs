using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Infrastructure.Payments;

/// <summary>
/// The payout "bank" until a connectIPS / bank transfer API is integrated.
/// It accepts every approved withdrawal into a manual queue and gives it a
/// reference; finance then makes the transfer in the bank's portal and marks
/// the request Paid (or Failed) in BackOffice with the bank's real reference.
/// </summary>
public sealed class ManualBankTransferGateway(ILogger<ManualBankTransferGateway> logger) : IBankTransferGateway
{
    public Task<BankTransferResult> SubmitAsync(
        Guid withdrawalId,
        string bankName,
        string? branchName,
        string accountName,
        string accountNumber,
        decimal amountNpr,
        CancellationToken cancellationToken = default)
    {
        var reference = $"MANUAL-{DateTimeOffset.UtcNow:yyyyMMdd}-{withdrawalId.ToString("N")[..8].ToUpperInvariant()}";

        // The account number is not logged; the withdrawal id is enough to find it.
        logger.LogInformation(
            "Withdrawal {WithdrawalId} queued for manual transfer of NPR {Amount} to {Bank} ({Reference}).",
            withdrawalId, amountNpr, bankName, reference);

        return Task.FromResult(new BankTransferResult(true, reference, null));
    }
}

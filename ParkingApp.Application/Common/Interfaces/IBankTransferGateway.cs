namespace ParkingApp.Application.Common.Interfaces;

/// <param name="Accepted">True when the bank (or the manual queue) took the transfer.</param>
/// <param name="Reference">The bank's or gateway's reference, kept on the request.</param>
/// <param name="Error">Why it was refused, when it was.</param>
public sealed record BankTransferResult(bool Accepted, string? Reference, string? Error);

/// <summary>
/// Hands an approved withdrawal to the bank. Today the implementation is a
/// manual queue: finance makes the transfer in the bank portal and marks the
/// request Paid in BackOffice. A connectIPS / bank API implementation can
/// replace it without touching the withdrawal flow.
/// </summary>
public interface IBankTransferGateway
{
    Task<BankTransferResult> SubmitAsync(
        Guid withdrawalId,
        string bankName,
        string? branchName,
        string accountName,
        string accountNumber,
        decimal amountNpr,
        CancellationToken cancellationToken = default);
}

using ParkingApp.Application.Notifications;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Jobs.Withdrawals;

/// <summary>
/// One run of the hourly payout job:
/// <list type="number">
/// <item>Every Approved request → Processing → handed to the bank →
/// SentToBank (or Failed if the bank refuses it).</item>
/// <item>Every Paid request whose receipt has not gone out → the owner gets
/// an email receipt with the earnings breakdown.</item>
/// </list>
/// Each request is saved on its own, under the row's concurrency token, so a
/// BackOffice action at the same moment wins cleanly instead of racing.
/// </summary>
public sealed class WithdrawalProcessingService(
    IApplicationDbContext context,
    IBankTransferGateway bank,
    IEmailSender emailSender,
    INotificationWriter notifications,
    ILogger<WithdrawalProcessingService> logger)
{
    public async Task<(int Sent, int Failed, int Receipts)> RunAsync(CancellationToken cancellationToken = default)
    {
        var (sent, failed) = await SubmitApprovedAsync(cancellationToken);
        var receipts = await SendReceiptsAsync(cancellationToken);

        logger.LogInformation(
            "Withdrawal job: {Sent} sent to bank, {Failed} failed, {Receipts} receipts emailed.",
            sent, failed, receipts);

        return (sent, failed, receipts);
    }

    private async Task<(int Sent, int Failed)> SubmitApprovedAsync(CancellationToken cancellationToken)
    {
        var approvedIds = await context.WithdrawalRequests
            .Where(w => w.Status == WithdrawalStatusEnum.Approved)
            .OrderBy(w => w.ReviewedAtUtc)
            .Select(w => w.Id)
            .ToListAsync(cancellationToken);

        int sent = 0, failed = 0;

        foreach (var id in approvedIds)
        {
            var withdrawal = await context.WithdrawalRequests.FirstAsync(w => w.Id == id, cancellationToken);
            if (withdrawal.Status != WithdrawalStatusEnum.Approved)
                continue;

            // Claim it first, so a second job instance (or a retry) cannot
            // submit the same transfer twice.
            withdrawal.StartProcessing(DateTimeOffset.UtcNow);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                logger.LogInformation("Withdrawal {WithdrawalId} was changed concurrently; skipping.", id);
                continue;
            }

            BankTransferResult result;
            try
            {
                result = await bank.SubmitAsync(
                    withdrawal.Id,
                    withdrawal.BankName,
                    withdrawal.BranchName,
                    withdrawal.AccountName,
                    withdrawal.AccountNumber,
                    withdrawal.NetPayoutNpr,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Unknown outcome: leave it in Processing for BackOffice to check
                // with the bank, rather than guessing and risking a double payment.
                logger.LogError(ex, "Bank submission for withdrawal {WithdrawalId} threw; left in Processing for manual check.", id);
                continue;
            }

            if (result.Accepted)
            {
                withdrawal.MarkSentToBank(result.Reference ?? $"REF-{withdrawal.Id:N}", DateTimeOffset.UtcNow);
                await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
                    NotificationMessages.WithdrawalSentToBank(withdrawal), cancellationToken);
                sent++;
            }
            else
            {
                withdrawal.MarkFailed(null, result.Error ?? "The bank refused the transfer.", DateTimeOffset.UtcNow);
                await notifications.ToProviderOwnerAsync(withdrawal.ProviderId,
                    NotificationMessages.WithdrawalFailed(withdrawal, result.Error ?? "The bank refused the transfer."), cancellationToken);
                failed++;
            }

            await context.SaveChangesAsync(cancellationToken);
        }

        return (sent, failed);
    }

    private async Task<int> SendReceiptsAsync(CancellationToken cancellationToken)
    {
        var due = await context.WithdrawalRequests
            .Where(w => w.Status == WithdrawalStatusEnum.Paid && w.ReceiptSentAtUtc == null)
            .Select(w => new
            {
                Withdrawal = w,
                IndividualEmail = w.Provider!.OwnerUser != null ? w.Provider.OwnerUser.Email : null,
                IndividualName = w.Provider!.OwnerUser != null ? w.Provider.OwnerUser.FullName : null,
                OrgOwnerEmail = context.UserOrganizations
                    .Where(m => m.OrganizationId == w.Provider!.OwnerOrganizationId
                                && m.Role == OrganizationRoleEnum.Owner)
                    .Select(m => m.User!.Email)
                    .FirstOrDefault(),
                OrgName = w.Provider!.OwnerOrganization != null ? w.Provider.OwnerOrganization.Name : null
            })
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var row in due)
        {
            var email = row.IndividualEmail ?? row.OrgOwnerEmail;
            var withdrawal = row.Withdrawal;

            if (string.IsNullOrWhiteSpace(email))
            {
                // Nowhere to send it; mark it so the job doesn't retry forever.
                logger.LogWarning("Withdrawal {WithdrawalId} is paid but the owner has no email; receipt skipped.", withdrawal.Id);
                withdrawal.MarkReceiptSent(DateTimeOffset.UtcNow);
                await context.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                await emailSender.SendAsync(
                    email,
                    $"Parkwo payout receipt — NPR {withdrawal.NetPayoutNpr:0.00}",
                    BuildReceipt(withdrawal, row.IndividualName ?? row.OrgName),
                    cancellationToken);

                withdrawal.MarkReceiptSent(DateTimeOffset.UtcNow);
                await context.SaveChangesAsync(cancellationToken);
                count++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Receipt for withdrawal {WithdrawalId} failed; retrying next run.", withdrawal.Id);
            }
        }

        return count;
    }

    /// <summary>The plain-text receipt: where the money came from, what was deducted, what was paid.</summary>
    public static string BuildReceipt(WithdrawalRequest w, string? ownerName)
    {
        var npr = CultureInfo.InvariantCulture;
        var from = w.EarningsFromUtc is { } f ? LocalTime.Format(f) : "your first booking";
        var masked = ParkingProvider.MaskAccountNumber(w.AccountNumber);

        return $"""
            Hi {(string.IsNullOrWhiteSpace(ownerName) ? "there" : ownerName.Trim())},

            Your Parkwo earnings have been paid.

            Earnings period: {from} to {LocalTime.Format(w.EarningsUntilUtc)}
            Paid bookings:   {w.PaidBookings}

            Booking revenue        NPR {w.BookingRevenueNpr.ToString("0.00", npr)}
            Overstay revenue     + NPR {w.OverstayRevenueNpr.ToString("0.00", npr)}
            Parkwo platform fee  − NPR {w.PlatformFeeNpr.ToString("0.00", npr)}
            ------------------------------------------
            Your earnings          NPR {w.EarningsNpr.ToString("0.00", npr)}
            Bank transfer fee    − NPR {w.TransferFeeNpr.ToString("0.00", npr)}
            ------------------------------------------
            Paid to you            NPR {w.NetPayoutNpr.ToString("0.00", npr)}

            Bank:      {w.BankName}{(w.BranchName is null ? "" : ", " + w.BranchName)}
            Account:   {w.AccountName} ({masked})
            Reference: {w.BankReference}
            Paid on:   {(w.CompletedAtUtc is { } c ? LocalTime.Format(c) : "")}
            Request:   {w.Id}

            Thank you for parking with Parkwo.
            — Team Parkwo
            """;
    }
}

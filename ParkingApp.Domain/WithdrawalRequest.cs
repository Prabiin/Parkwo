using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// A parking owner asking Parkwo to pay out their earnings. Riders pay
/// Parkwo's merchant account; this row is how the owner's share leaves it.
/// <para>
/// A request always covers a time range of earnings,
/// [<see cref="EarningsFromUtc"/>, <see cref="EarningsUntilUtc"/>). The
/// amounts and the bank account are snapshotted when it is created, so the
/// figure the owner saw, the figure BackOffice approves and the figure sent to
/// the bank are the same number, and a later change of bank account cannot
/// redirect a request that is already in flight.
/// </para>
/// See <see cref="WithdrawalStatusEnum"/> for the status flow.
/// </summary>
public class WithdrawalRequest : AuditableEntity
{
    public Guid ProviderId { get; private set; }
    public Guid RequestedByUserId { get; private set; }
    public WithdrawalStatusEnum Status { get; private set; }

    // ---- What is being paid (snapshot) ----

    /// <summary>Start of the earnings window; null for a provider's first withdrawal.</summary>
    public DateTimeOffset? EarningsFromUtc { get; private set; }
    public DateTimeOffset EarningsUntilUtc { get; private set; }
    public decimal BookingRevenueNpr { get; private set; }
    public decimal OverstayRevenueNpr { get; private set; }
    public decimal PlatformFeeNpr { get; private set; }

    /// <summary>The owner's earnings for the window: bookings − platform fee + overstay.</summary>
    public decimal EarningsNpr { get; private set; }

    /// <summary>The bank transfer charge, taken from the owner's earnings.</summary>
    public decimal TransferFeeNpr { get; private set; }

    /// <summary>What actually reaches the owner's bank: earnings − transfer fee.</summary>
    public decimal NetPayoutNpr { get; private set; }

    public int PaidBookings { get; private set; }

    // ---- Where it goes (snapshot) ----

    public string BankName { get; private set; } = default!;
    public string? BranchName { get; private set; }
    public string AccountName { get; private set; } = default!;
    public string AccountNumber { get; private set; } = default!;

    // ---- Who did what, when ----

    public DateTimeOffset RequestedAtUtc { get; private set; }
    public Guid? ReviewedByBackOfficeUserId { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }

    /// <summary>The BackOffice note on approval, or the reason on rejection.</summary>
    public string? ReviewNote { get; private set; }

    public DateTimeOffset? ProcessingStartedAtUtc { get; private set; }
    public DateTimeOffset? SentToBankAtUtc { get; private set; }

    /// <summary>The bank's or gateway's reference for the transfer.</summary>
    public string? BankReference { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public Guid? CompletedByBackOfficeUserId { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public DateTimeOffset? ReceiptSentAtUtc { get; private set; }

    /// <summary>Optimistic-concurrency token (Postgres xmin), so BackOffice and the job can't both move a request.</summary>
    public uint Version { get; private set; }

    public ParkingProvider? Provider { get; private set; }

    public static readonly WithdrawalStatusEnum[] OpenStatuses =
    [
        WithdrawalStatusEnum.Requested,
        WithdrawalStatusEnum.Approved,
        WithdrawalStatusEnum.Processing,
        WithdrawalStatusEnum.SentToBank
    ];

    /// <summary>Statuses that give the earnings back to the owner's balance.</summary>
    public static readonly WithdrawalStatusEnum[] ReleasedStatuses =
    [
        WithdrawalStatusEnum.Rejected,
        WithdrawalStatusEnum.Failed,
        WithdrawalStatusEnum.Cancelled
    ];

    private WithdrawalRequest() { }

    public static WithdrawalRequest Create(
        Guid providerId,
        Guid requestedByUserId,
        DateTimeOffset? earningsFromUtc,
        DateTimeOffset earningsUntilUtc,
        decimal bookingRevenueNpr,
        decimal overstayRevenueNpr,
        decimal platformFeeNpr,
        decimal earningsNpr,
        decimal transferFeeNpr,
        int paidBookings,
        string bankName,
        string? branchName,
        string accountName,
        string accountNumber,
        DateTimeOffset nowUtc)
    {
        if (earningsNpr - transferFeeNpr <= 0)
            throw new InvalidOperationException("A withdrawal must pay out more than its transfer fee.");

        return new WithdrawalRequest
        {
            ProviderId = providerId,
            RequestedByUserId = requestedByUserId,
            Status = WithdrawalStatusEnum.Requested,
            EarningsFromUtc = earningsFromUtc,
            EarningsUntilUtc = earningsUntilUtc,
            BookingRevenueNpr = bookingRevenueNpr,
            OverstayRevenueNpr = overstayRevenueNpr,
            PlatformFeeNpr = platformFeeNpr,
            EarningsNpr = earningsNpr,
            TransferFeeNpr = transferFeeNpr,
            NetPayoutNpr = earningsNpr - transferFeeNpr,
            PaidBookings = paidBookings,
            BankName = bankName,
            BranchName = branchName,
            AccountName = accountName,
            AccountNumber = accountNumber,
            RequestedAtUtc = nowUtc,
            CreatedAtUtc = nowUtc,
            CreatedBy = requestedByUserId
        };
    }

    public bool IsOpen => OpenStatuses.Contains(Status);

    public void Cancel(DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.Requested, "cancel");
        Status = WithdrawalStatusEnum.Cancelled;
        CancelledAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void Approve(Guid backOfficeUserId, string? note, DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.Requested, "approve");
        Status = WithdrawalStatusEnum.Approved;
        ReviewedByBackOfficeUserId = backOfficeUserId;
        ReviewedAtUtc = nowUtc;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Touch(backOfficeUserId, nowUtc);
    }

    public void Reject(Guid backOfficeUserId, string reason, DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.Requested, "reject");
        Status = WithdrawalStatusEnum.Rejected;
        ReviewedByBackOfficeUserId = backOfficeUserId;
        ReviewedAtUtc = nowUtc;
        ReviewNote = reason.Trim();
        CompletedAtUtc = nowUtc;
        Touch(backOfficeUserId, nowUtc);
    }

    /// <summary>The job has picked the request up and is about to hand it to the bank.</summary>
    public void StartProcessing(DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.Approved, "start processing");
        Status = WithdrawalStatusEnum.Processing;
        ProcessingStartedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>The bank (or the manual transfer queue) has accepted the transfer; it is now at the bank's end.</summary>
    public void MarkSentToBank(string reference, DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.Processing, "mark as sent to bank");
        Status = WithdrawalStatusEnum.SentToBank;
        SentToBankAtUtc = nowUtc;
        BankReference = reference;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>The money has reached the owner's account.</summary>
    public void MarkPaid(Guid? backOfficeUserId, string? bankReference, DateTimeOffset nowUtc)
    {
        Require(WithdrawalStatusEnum.SentToBank, "mark as paid");
        Status = WithdrawalStatusEnum.Paid;
        if (!string.IsNullOrWhiteSpace(bankReference))
            BankReference = bankReference.Trim();
        CompletedAtUtc = nowUtc;
        CompletedByBackOfficeUserId = backOfficeUserId;
        Touch(backOfficeUserId, nowUtc);
    }

    /// <summary>The transfer did not go through; the earnings return to the owner's balance.</summary>
    public void MarkFailed(Guid? backOfficeUserId, string reason, DateTimeOffset nowUtc)
    {
        if (Status is not (WithdrawalStatusEnum.Processing or WithdrawalStatusEnum.SentToBank))
            throw new InvalidOperationException($"Cannot mark as failed a withdrawal that is {Status}.");

        Status = WithdrawalStatusEnum.Failed;
        FailureReason = reason.Trim();
        CompletedAtUtc = nowUtc;
        CompletedByBackOfficeUserId = backOfficeUserId;
        Touch(backOfficeUserId, nowUtc);
    }

    public void MarkReceiptSent(DateTimeOffset nowUtc) => ReceiptSentAtUtc = nowUtc;

    private void Require(WithdrawalStatusEnum expected, string verb)
    {
        if (Status != expected)
            throw new InvalidOperationException($"Cannot {verb} a withdrawal that is {Status}.");
    }

    private void Touch(Guid? by, DateTimeOffset nowUtc)
    {
        UpdatedAtUtc = nowUtc;
        UpdatedBy = by;
    }
}

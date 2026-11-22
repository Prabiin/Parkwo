namespace ParkingApp.Application.Configuration;

/// <summary>
/// Rules for owner withdrawals. Section "Payouts"; every value has a default,
/// so the section is optional. Override with Payouts__* environment variables.
/// </summary>
public sealed class PayoutSettings
{
    public const string SectionName = "Payouts";

    /// <summary>
    /// Days after a period closes before its earnings can be withdrawn, so a
    /// late refund or dispute can still be taken off before the money leaves.
    /// </summary>
    public int HoldingDays { get; set; } = 3;

    /// <summary>
    /// Smallest earnings amount that can be withdrawn. Below this the transfer
    /// fee is not worth paying; the balance simply rolls into the next period.
    /// </summary>
    public decimal MinimumWithdrawalNpr { get; set; } = 500m;

    /// <summary>The bank transfer charge, deducted from the owner's earnings and shown on their receipt.</summary>
    public decimal TransferFeeNpr { get; set; } = 10m;
}

using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

public class ParkingProvider : AuditableEntity
{
    public ProviderTypeEnum ProviderType { get; set; }
    public Guid? OwnerUserId { get; set; }
    public Guid? OwnerOrganizationId { get; set; }

    /// <summary>
    /// How often the owner may withdraw: earnings become withdrawable once the
    /// week (Sunday–Saturday) or calendar month they were earned in has closed.
    /// </summary>
    public PayoutFrequencyEnum PayoutFrequency { get; set; } = PayoutFrequencyEnum.Monthly;

    // Payout bank account. Riders pay Parkwo; Parkwo then pays the owner's
    // share here. Nullable only for providers registered before this field
    // existed; every new registration must supply it.
    public string? PayoutBankName { get; private set; }
    public string? PayoutBranchName { get; private set; }
    public string? PayoutAccountName { get; private set; }
    public string? PayoutAccountNumber { get; private set; }
    public DateTimeOffset? PayoutAccountUpdatedAtUtc { get; private set; }

    /// <summary>
    /// Set by BackOffice once the account has been checked against the owner
    /// (name match, a test credit, or a bank letter). Null means "do not pay
    /// out yet". Every change of account clears it, so a hijacked login cannot
    /// quietly redirect earnings to another account.
    /// </summary>
    public DateTimeOffset? PayoutAccountVerifiedAtUtc { get; private set; }

    public bool HasPayoutAccount => PayoutAccountNumber is not null;

    public void SetPayoutAccount(string bankName, string? branchName, string accountName, string accountNumber)
    {
        var number = accountNumber.Trim().ToUpperInvariant();
        var changed = PayoutAccountNumber != number
                      || PayoutBankName != bankName.Trim()
                      || PayoutAccountName != accountName.Trim();

        PayoutBankName = bankName.Trim();
        PayoutBranchName = string.IsNullOrWhiteSpace(branchName) ? null : branchName.Trim();
        PayoutAccountName = accountName.Trim();
        PayoutAccountNumber = number;
        PayoutAccountUpdatedAtUtc = DateTimeOffset.UtcNow;

        if (changed)
            PayoutAccountVerifiedAtUtc = null;
    }

    public void MarkPayoutAccountVerified(DateTimeOffset atUtc) => PayoutAccountVerifiedAtUtc = atUtc;

    /// <summary>The account number with all but its last four characters hidden, for display.</summary>
    public static string? MaskAccountNumber(string? accountNumber)
        => accountNumber is null
            ? null
            : accountNumber.Length <= 4
                ? accountNumber
                : new string('•', accountNumber.Length - 4) + accountNumber[^4..];

    // Navigation properties
    public User? OwnerUser { get; set; }
    public Organization? OwnerOrganization { get; set; }
    public ICollection<ParkingFacility> Facilities { get; set; } = [];
}
namespace ParkingApp.Domain;

/// <summary>
/// A value set from BackOffice Settings that overrides the code default for
/// one setting (see the settings catalog in the Application layer). A setting
/// with no row uses its default, so a fresh database works untouched and
/// "reset to default" is simply deleting the row.
/// </summary>
public class SystemSetting
{
    /// <summary>Catalog key, e.g. "Payout.MinimumWithdrawalNpr".</summary>
    public string Key { get; set; } = default!;

    /// <summary>The value as text, already validated and normalized for its type.</summary>
    public string Value { get; set; } = default!;

    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>BackOffice user who last changed it.</summary>
    public Guid? UpdatedBy { get; set; }
}

using System.Globalization;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Application.Settings;

/// <summary>Booking limits from Settings &gt; Default values.</summary>
public sealed record BookingLimits(
    int RiderPaymentHoldMinutes,
    int WalkInPaymentHoldMinutes,
    int MaxWalkInHours,
    int MaxBookingHours,
    int MaxAdvanceDays)
{
    public static BookingLimits Defaults => SystemSettingsSnapshot.Defaults.Booking;
}

/// <summary>Grace periods at the gate from Settings &gt; Default values.</summary>
public sealed record GateGrace(int EarlyEntryMinutes, int LateEntryMinutes, int OverstayMinutes)
{
    public static GateGrace Defaults => SystemSettingsSnapshot.Defaults.Gate;
}

/// <summary>Production OTP limits from Settings &gt; Default values.</summary>
public sealed record OtpLimits(
    int SendPerIpLimit,
    int SendPerIpWindowMinutes,
    int VerifyPerIpLimit,
    int VerifyPerIpWindowMinutes,
    int SendPerPhoneLimit,
    int SendPerPhoneWindowMinutes);

/// <summary>Parkwo's own bank account.</summary>
public sealed record ParkwoBankAccount(string BankName, string BranchName, string AccountName, string AccountNumber);

/// <summary>
/// Every setting's current value: the saved value where BackOffice set one,
/// the catalog default otherwise. Immutable, so one request sees one
/// consistent set even if someone saves mid-request.
/// </summary>
public sealed class SystemSettingsSnapshot
{
    public static readonly SystemSettingsSnapshot Defaults = new(new Dictionary<string, string>());

    private readonly IReadOnlyDictionary<string, string> _overrides;

    public SystemSettingsSnapshot(IReadOnlyDictionary<string, string> overrides)
    {
        // A stored value that no longer passes the catalog's checks (a key
        // removed or a limit tightened since) falls back to the default
        // instead of breaking the apps.
        _overrides = overrides
            .Where(o => SystemSettingCatalog.ByKey.TryGetValue(o.Key, out var d)
                        && SystemSettingCatalog.Normalize(d, o.Value).Error is null)
            .ToDictionary(o => o.Key, o => o.Value, StringComparer.Ordinal);

        Pricing = new ParkwoPricingSettings
        {
            TwoWheelerPricePerHourNpr = Decimal(SettingKeys.TwoWheelerPricePerHourNpr),
            FourWheelerPricePerHourNpr = Decimal(SettingKeys.FourWheelerPricePerHourNpr)
        };
        Booking = new BookingLimits(
            Int(SettingKeys.RiderPaymentHoldMinutes),
            Int(SettingKeys.WalkInPaymentHoldMinutes),
            Int(SettingKeys.MaxWalkInHours),
            Int(SettingKeys.MaxBookingHours),
            Int(SettingKeys.MaxAdvanceDays));
        Gate = new GateGrace(
            Int(SettingKeys.EarlyEntryGraceMinutes),
            Int(SettingKeys.LateEntryGraceMinutes),
            Int(SettingKeys.OverstayGraceMinutes));
        Payout = new PayoutSettings
        {
            HoldingDays = Int(SettingKeys.PayoutHoldingDays),
            MinimumWithdrawalNpr = Decimal(SettingKeys.MinimumWithdrawalNpr),
            TransferFeeNpr = Decimal(SettingKeys.TransferFeeNpr)
        };
        Standards = new ParkingStandards
        {
            TwoWheelerAreaSqM = Decimal(SettingKeys.TwoWheelerAreaSqM),
            FourWheelerAreaSqM = Decimal(SettingKeys.FourWheelerAreaSqM)
        };
        Upload = new UploadSettings
        {
            MaxImageSizeInMB = Int(SettingKeys.MaxImageSizeInMb),
            AllowedImageTypes = Text(SettingKeys.AllowedImageTypes).Split(',', StringSplitOptions.RemoveEmptyEntries)
        };
        Nearby = new NearbySettings { NearMeRadiusKm = (double)Decimal(SettingKeys.NearMeRadiusKm) };
        Otp = new OtpLimits(
            Int(SettingKeys.OtpSendPerIpLimit),
            Int(SettingKeys.OtpSendPerIpWindowMinutes),
            Int(SettingKeys.OtpVerifyPerIpLimit),
            Int(SettingKeys.OtpVerifyPerIpWindowMinutes),
            Int(SettingKeys.OtpSendPerPhoneLimit),
            Int(SettingKeys.OtpSendPerPhoneWindowMinutes));
        Bank = new ParkwoBankAccount(
            Text(SettingKeys.BankName),
            Text(SettingKeys.BankBranchName),
            Text(SettingKeys.BankAccountName),
            Text(SettingKeys.BankAccountNumber));
        PlatformFlatFeeNpr = Decimal(SettingKeys.PlatformFlatFeeNpr);
    }

    public ParkwoPricingSettings Pricing { get; }
    public BookingLimits Booking { get; }
    public GateGrace Gate { get; }
    public PayoutSettings Payout { get; }
    public ParkingStandards Standards { get; }
    public UploadSettings Upload { get; }
    public NearbySettings Nearby { get; }
    public OtpLimits Otp { get; }
    public ParkwoBankAccount Bank { get; }

    /// <summary>Rate calculator only for now; bookings do not charge it yet.</summary>
    public decimal PlatformFlatFeeNpr { get; }

    /// <summary>The value in effect, as stored text.</summary>
    public string Text(string key)
        => _overrides.TryGetValue(key, out var value) ? value : SystemSettingCatalog.ByKey[key].DefaultValue;

    /// <summary>True when BackOffice saved a value for this key.</summary>
    public bool IsOverridden(string key) => _overrides.ContainsKey(key);

    public int Int(string key) => int.Parse(Text(key), CultureInfo.InvariantCulture);

    public decimal Decimal(string key) => decimal.Parse(Text(key), CultureInfo.InvariantCulture);
}

/// <summary>
/// Current settings for both the API and the job process. Values are cached in
/// memory and reloaded from the database every few seconds, so a change saved
/// in BackOffice reaches every running app without a restart or deploy.
/// </summary>
public interface ISystemSettings
{
    /// <summary>The latest loaded values (defaults until the first load).</summary>
    SystemSettingsSnapshot Current { get; }

    /// <summary>Reloads from the database now, e.g. right after a save.</summary>
    Task<SystemSettingsSnapshot> RefreshAsync(CancellationToken cancellationToken = default);
}

using System.Globalization;
using System.Text.RegularExpressions;

namespace ParkingApp.Application.Settings;

public enum SystemSettingType
{
    Integer = 1,
    Decimal = 2,
    Text = 3,

    /// <summary>Comma-separated short lowercase codes, e.g. "jpg,jpeg,png".</summary>
    CodeList = 4
}

/// <summary>The BackOffice Settings page a setting is edited on.</summary>
public static class SystemSettingPages
{
    public const string DefaultValues = "DefaultValues";
}

/// <summary>One editable setting: where it shows, what it means, its default and limits.</summary>
public sealed record SystemSettingDefinition(
    string Key,
    string Page,
    string Group,
    string Label,
    string Description,
    SystemSettingType Type,
    string DefaultValue,
    decimal? Min = null,
    decimal? Max = null,
    string? Unit = null,
    int MaxLength = 200);

/// <summary>Setting keys, so code never repeats a string.</summary>
public static class SettingKeys
{
    public const string BankName = "ParkwoBank.BankName";
    public const string BankBranchName = "ParkwoBank.BranchName";
    public const string BankAccountName = "ParkwoBank.AccountName";
    public const string BankAccountNumber = "ParkwoBank.AccountNumber";

    public const string TwoWheelerPricePerHourNpr = "Pricing.TwoWheelerPricePerHourNpr";
    public const string FourWheelerPricePerHourNpr = "Pricing.FourWheelerPricePerHourNpr";

    public const string RiderPaymentHoldMinutes = "Booking.RiderPaymentHoldMinutes";
    public const string WalkInPaymentHoldMinutes = "Booking.WalkInPaymentHoldMinutes";
    public const string MaxWalkInHours = "Booking.MaxWalkInHours";
    public const string MaxBookingHours = "Booking.MaxBookingHours";
    public const string MaxAdvanceDays = "Booking.MaxAdvanceDays";

    public const string EarlyEntryGraceMinutes = "Gate.EarlyEntryGraceMinutes";
    public const string LateEntryGraceMinutes = "Gate.LateEntryGraceMinutes";
    public const string OverstayGraceMinutes = "Gate.OverstayGraceMinutes";

    public const string PayoutHoldingDays = "Payout.HoldingDays";
    public const string MinimumWithdrawalNpr = "Payout.MinimumWithdrawalNpr";
    public const string TransferFeeNpr = "Payout.TransferFeeNpr";

    public const string TwoWheelerAreaSqM = "Compliance.TwoWheelerAreaSqM";
    public const string FourWheelerAreaSqM = "Compliance.FourWheelerAreaSqM";

    public const string MaxImageSizeInMb = "Upload.MaxImageSizeInMB";
    public const string AllowedImageTypes = "Upload.AllowedImageTypes";

    public const string NearMeRadiusKm = "Search.NearMeRadiusKm";

    public const string OtpSendPerIpLimit = "Otp.SendPerIpLimit";
    public const string OtpSendPerIpWindowMinutes = "Otp.SendPerIpWindowMinutes";
    public const string OtpVerifyPerIpLimit = "Otp.VerifyPerIpLimit";
    public const string OtpVerifyPerIpWindowMinutes = "Otp.VerifyPerIpWindowMinutes";
    public const string OtpSendPerPhoneLimit = "Otp.SendPerPhoneLimit";
    public const string OtpSendPerPhoneWindowMinutes = "Otp.SendPerPhoneWindowMinutes";

    public const string PlatformFlatFeeNpr = "ParkwoFee.FlatFeePerBookingNpr";
}

/// <summary>
/// Every setting BackOffice can change. The defaults here are what the apps use
/// until someone saves a different value, so a new environment works untouched.
/// Adding a setting is one entry here plus the code that reads it.
/// </summary>
public static partial class SystemSettingCatalog
{
    /// <summary>
    /// False until bookings, gate, payouts, uploads and OTP read these values
    /// instead of configuration. Flip it in the same change as that switch-over.
    /// </summary>
    public const bool AppliesToOperations = false;

    public const string NotInUseNote =
        "Preview: these values are saved but the apps still use their current configuration. "
        + "They take effect once the switch-over is released.";

    private const string D = SystemSettingPages.DefaultValues;

    public static readonly IReadOnlyList<SystemSettingDefinition> All =
    [
        // Parkwo's own bank account (shown to providers and on documents).
        new(SettingKeys.BankName, D, "Parkwo bank account", "Bank name",
            "Bank where Parkwo receives money.", SystemSettingType.Text, "", MaxLength: 150),
        new(SettingKeys.BankBranchName, D, "Parkwo bank account", "Branch name",
            "Branch of that bank.", SystemSettingType.Text, "", MaxLength: 150),
        new(SettingKeys.BankAccountName, D, "Parkwo bank account", "Account name",
            "Name the account is registered under.", SystemSettingType.Text, "", MaxLength: 150),
        new(SettingKeys.BankAccountNumber, D, "Parkwo bank account", "Account number",
            "Parkwo's account number.", SystemSettingType.Text, "", MaxLength: 50),

        // Pricing (until per-facility parking charge rules replace it).
        new(SettingKeys.TwoWheelerPricePerHourNpr, D, "Pricing", "Two-wheeler price per hour",
            "Charged per started hour for scooters and motorcycles, on rider bookings, walk-ins and overstay. Shown on the facility list and detail screens.",
            SystemSettingType.Decimal, "40", 0, 100000, "NPR"),
        new(SettingKeys.FourWheelerPricePerHourNpr, D, "Pricing", "Four-wheeler price per hour",
            "Charged per started hour for cars, jeeps and vans, on rider bookings, walk-ins and overstay. Shown on the facility list and detail screens.",
            SystemSettingType.Decimal, "100", 0, 100000, "NPR"),

        // Bookings.
        new(SettingKeys.RiderPaymentHoldMinutes, D, "Bookings", "Rider payment hold",
            "How long a space is held for a rider to pay after tapping Book. Unpaid bookings are released after this.",
            SystemSettingType.Integer, "5", 1, 60, "minutes"),
        new(SettingKeys.WalkInPaymentHoldMinutes, D, "Bookings", "Walk-in payment hold",
            "How long a space is held while a walk-in rider pays at the gate.",
            SystemSettingType.Integer, "10", 1, 60, "minutes"),
        new(SettingKeys.MaxWalkInHours, D, "Bookings", "Longest walk-in",
            "The most hours gate staff can enter for a walk-in.",
            SystemSettingType.Integer, "24", 1, 168, "hours"),
        new(SettingKeys.MaxBookingHours, D, "Bookings", "Longest booking",
            "The longest a single booking or availability window can be.",
            SystemSettingType.Integer, "168", 1, 720, "hours"),
        new(SettingKeys.MaxAdvanceDays, D, "Bookings", "Book ahead",
            "How many days ahead riders can check availability and book.",
            SystemSettingType.Integer, "7", 0, 90, "days"),

        // Gate.
        new(SettingKeys.EarlyEntryGraceMinutes, D, "Gate", "Early entry allowed",
            "How early before the booked start a rider may enter.",
            SystemSettingType.Integer, "15", 0, 240, "minutes"),
        new(SettingKeys.LateEntryGraceMinutes, D, "Gate", "Late entry allowed",
            "How long after the booking ends a pass still lets the rider in.",
            SystemSettingType.Integer, "30", 0, 240, "minutes"),
        new(SettingKeys.OverstayGraceMinutes, D, "Gate", "Free overstay",
            "Leaving this late is free; beyond it the overstay is charged.",
            SystemSettingType.Integer, "10", 0, 240, "minutes"),

        // Owner payouts.
        new(SettingKeys.PayoutHoldingDays, D, "Owner payouts", "Holding days",
            "Days after a payout period ends before its earnings can be withdrawn, so refunds and disputes can land first.",
            SystemSettingType.Integer, "3", 0, 60, "days"),
        new(SettingKeys.MinimumWithdrawalNpr, D, "Owner payouts", "Minimum withdrawal",
            "The smallest amount an owner can withdraw.",
            SystemSettingType.Decimal, "500", 0, 1000000, "NPR"),
        new(SettingKeys.TransferFeeNpr, D, "Owner payouts", "Bank transfer fee",
            "Taken from each withdrawal to cover the bank transfer.",
            SystemSettingType.Decimal, "10", 0, 10000, "NPR"),

        // Compliance.
        new(SettingKeys.TwoWheelerAreaSqM, D, "Compliance", "Area per two-wheeler",
            "Space one scooter or motorcycle needs. Used to warn when a facility claims more spaces than its land fits.",
            SystemSettingType.Decimal, "2", 0.1m, 100, "m²"),
        new(SettingKeys.FourWheelerAreaSqM, D, "Compliance", "Area per four-wheeler",
            "Space one car needs. Used to warn when a facility claims more spaces than its land fits.",
            SystemSettingType.Decimal, "12.5", 0.1m, 100, "m²"),

        // Uploads.
        new(SettingKeys.MaxImageSizeInMb, D, "Uploads", "Largest image",
            "Biggest photo users and staff can upload (licenses, profiles, facilities, banners).",
            SystemSettingType.Integer, "5", 1, 50, "MB"),
        new(SettingKeys.AllowedImageTypes, D, "Uploads", "Allowed image types",
            "File extensions accepted for photo uploads, separated by commas.",
            SystemSettingType.CodeList, "jpg,jpeg,png", MaxLength: 100),

        // Rider search.
        new(SettingKeys.NearMeRadiusKm, D, "Rider search", "Near me radius",
            "How far around the rider \"near me\" looks for parking.",
            SystemSettingType.Decimal, "1", 0.1m, 50, "km"),

        // OTP limits (production; development keeps lenient limits).
        new(SettingKeys.OtpSendPerIpLimit, D, "OTP limits", "OTP sends per device",
            "How many OTP texts one network address can request in the window below.",
            SystemSettingType.Integer, "5", 1, 1000, "requests"),
        new(SettingKeys.OtpSendPerIpWindowMinutes, D, "OTP limits", "OTP send window (device)",
            "The window for the limit above.",
            SystemSettingType.Integer, "15", 1, 1440, "minutes"),
        new(SettingKeys.OtpVerifyPerIpLimit, D, "OTP limits", "OTP checks per device",
            "How many OTP codes one network address can try in the window below.",
            SystemSettingType.Integer, "20", 1, 1000, "attempts"),
        new(SettingKeys.OtpVerifyPerIpWindowMinutes, D, "OTP limits", "OTP check window",
            "The window for the limit above.",
            SystemSettingType.Integer, "15", 1, 1440, "minutes"),
        new(SettingKeys.OtpSendPerPhoneLimit, D, "OTP limits", "OTP sends per phone",
            "How many OTP texts one phone number can receive in the window below.",
            SystemSettingType.Integer, "3", 1, 100, "texts"),
        new(SettingKeys.OtpSendPerPhoneWindowMinutes, D, "OTP limits", "OTP send window (phone)",
            "The window for the limit above.",
            SystemSettingType.Integer, "60", 1, 1440, "minutes"),

        // Used by the rate calculator as its default flat fee.
        new(SettingKeys.PlatformFlatFeeNpr, D, "Parkwo fee", "Flat platform fee per booking",
            "Parkwo's fixed cut per booking. The rate calculator uses it when no fee is entered. Bookings do not charge it yet.",
            SystemSettingType.Decimal, "5", 0, 100000, "NPR")
    ];

    public static readonly IReadOnlyDictionary<string, SystemSettingDefinition> ByKey =
        All.ToDictionary(d => d.Key, StringComparer.Ordinal);

    public static IEnumerable<SystemSettingDefinition> ForPage(string page)
        => All.Where(d => d.Page == page);

    /// <summary>
    /// Checks a submitted value and returns it in stored form (trimmed,
    /// invariant number format, lowercase codes), or an error to show.
    /// </summary>
    public static (string? Value, string? Error) Normalize(SystemSettingDefinition definition, string? raw)
    {
        var value = (raw ?? string.Empty).Trim();

        switch (definition.Type)
        {
            case SystemSettingType.Integer:
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole))
                    return (null, $"{definition.Label} must be a whole number.");
                if (OutOfRange(definition, whole) is { } intError)
                    return (null, intError);
                return (whole.ToString(CultureInfo.InvariantCulture), null);

            case SystemSettingType.Decimal:
                if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                    return (null, $"{definition.Label} must be a number.");
                if (decimal.Round(number, 2) != number)
                    return (null, $"{definition.Label} can have at most 2 decimal places.");
                if (OutOfRange(definition, number) is { } decimalError)
                    return (null, decimalError);
                return (number.ToString("0.##", CultureInfo.InvariantCulture), null);

            case SystemSettingType.CodeList:
                var codes = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(c => c.TrimStart('.').ToLowerInvariant())
                    .Distinct()
                    .ToList();
                if (codes.Count == 0)
                    return (null, $"{definition.Label} needs at least one value.");
                if (codes.Any(c => !CodePattern().IsMatch(c)))
                    return (null, $"{definition.Label} may only hold short codes like jpg or png, separated by commas.");
                var list = string.Join(',', codes);
                return list.Length > definition.MaxLength
                    ? (null, $"{definition.Label} is too long.")
                    : (list, null);

            default:
                return value.Length > definition.MaxLength
                    ? (null, $"{definition.Label} can be at most {definition.MaxLength} characters.")
                    : (value, null);
        }
    }

    private static string? OutOfRange(SystemSettingDefinition definition, decimal value)
    {
        if (definition.Min is { } min && value < min)
            return $"{definition.Label} must be at least {min.ToString("0.##", CultureInfo.InvariantCulture)}.";
        if (definition.Max is { } max && value > max)
            return $"{definition.Label} must be at most {max.ToString("0.##", CultureInfo.InvariantCulture)}.";
        return null;
    }

    [GeneratedRegex("^[a-z0-9]{1,10}$")]
    private static partial Regex CodePattern();
}

namespace ParkingApp.Application.Configuration;

/// <summary>
/// NestSMS account settings. One API key serves both the rider OTP flow and
/// the BackOffice SMS console; the console works wherever the key is set,
/// while OTPs are only sent by SMS in Production (see the IOtpSender
/// registration).
/// </summary>
public sealed class NestSmsSettings
{
    public const string SectionName = "Sms:NestSms";
    public string BaseUrl { get; set; } = "https://auth.nestsms.com/api";
    public string? ApiKey { get; set; }
    public Guid TemplateId { get; set; }
    public string AppName { get; set; } = "Parkwo";
    public string? SenderId { get; set; }
    public bool ProductionDeliveryEnabled { get; set; }

    /// <summary>The key is set: the BackOffice console can call NestSMS.</summary>
    public bool IsKeyConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    /// <summary>Key and OTP template are set: rider OTPs can be sent.</summary>
    public bool IsLiveConfigured => IsKeyConfigured && TemplateId != Guid.Empty;

    /// <summary>"live", "test" or "unknown", from NestSMS's key prefix (nsms_liv_ / nsms_test_).</summary>
    public static string KeyTypeOf(string? key)
        => key switch
        {
            null or "" => "none",
            _ when key.StartsWith("nsms_liv_", StringComparison.Ordinal) => "live",
            _ when key.StartsWith("nsms_test_", StringComparison.Ordinal) => "test",
            _ => "unknown"
        };
}

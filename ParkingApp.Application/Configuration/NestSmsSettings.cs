namespace ParkingApp.Application.Configuration;

public sealed class NestSmsSettings
{
    public const string SectionName = "Sms:NestSms";
    public string BaseUrl { get; set; } = "https://auth.nestsms.com/api";
    public string? ApiKey { get; set; }
    public string? ConsoleApiKey { get; set; }
    public Guid TemplateId { get; set; }
    public string AppName { get; set; } = "Parkwo";
    public string? SenderId { get; set; }
    public bool ProductionDeliveryEnabled { get; set; }
    public bool IsLiveConfigured => !string.IsNullOrWhiteSpace(ApiKey) && TemplateId != Guid.Empty;
    public bool IsConsoleConfigured => !string.IsNullOrWhiteSpace(ConsoleApiKey);
}

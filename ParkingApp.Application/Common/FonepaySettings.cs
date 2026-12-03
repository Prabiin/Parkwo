namespace ParkingApp.Application.Configuration;

/// <summary>
/// Fonepay corporate (FoneBiz) account used to generate dynamic QR codes on
/// staff devices. Optional section: the gateway is registered only when the
/// login and the merchant/terminal ids are all set, so an unconfigured
/// deployment simply does not offer Fonepay.
/// <para>
/// Env vars: Fonepay__Username, Fonepay__Password, Fonepay__CorporateCode,
/// Fonepay__LinkedMerchantId, Fonepay__SubMerchantId, Fonepay__TerminalId.
/// </para>
/// </summary>
public sealed class FonepaySettings
{
    public const string SectionName = "Fonepay";

    /// <summary>API root; login and QR paths are relative to it.</summary>
    public string BaseUrl { get; set; } = "https://corporate-kong.fonepay.com/corporate/";

    /// <summary>The FoneBiz web origin. Fonepay's API expects requests to carry it as Origin and Referer.</summary>
    public string PortalOrigin { get; set; } = "https://fonebiz.fonepay.com";

    /// <summary>FoneBiz login (email or username). A secret: env var only.</summary>
    public string? Username { get; set; }

    /// <summary>FoneBiz password. A secret: env var only, never appsettings.</summary>
    public string? Password { get; set; }

    public string ClientCode { get; set; } = "CORPORATE_USER";

    public string? CorporateCode { get; set; }

    /// <summary>Linked merchant in the QR URL (…/linked-merchants/{id}/qr/dynamic).</summary>
    public long LinkedMerchantId { get; set; }

    public long SubMerchantId { get; set; }

    public long TerminalId { get; set; }

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(Username)
           && !string.IsNullOrWhiteSpace(Password)
           && !string.IsNullOrWhiteSpace(CorporateCode)
           && LinkedMerchantId > 0
           && SubMerchantId > 0
           && TerminalId > 0;
}

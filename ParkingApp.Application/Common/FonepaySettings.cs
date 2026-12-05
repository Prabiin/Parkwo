namespace ParkingApp.Application.Configuration;

/// <summary>
/// Fonepay merchant Dynamic QR API (the "third party" merchant integration
/// Fonepay/the acquiring bank issues to a merchant). Optional section: the
/// gateway is registered only when the merchant code, API login and secret key
/// are all set, so an unconfigured deployment simply does not offer Fonepay.
/// <para>
/// Env vars: Fonepay__BaseUrl, Fonepay__MerchantCode, Fonepay__Username,
/// Fonepay__Password, Fonepay__SecretKey.
/// </para>
/// </summary>
public sealed class FonepaySettings
{
    public const string SectionName = "Fonepay";

    /// <summary>Live server. Point <see cref="BaseUrl"/> here for production.</summary>
    public const string LiveBaseUrl = "https://merchantapi.fonepay.com/api/merchant/merchantDetailsForThirdParty/";

    /// <summary>Fonepay's test server (no real money).</summary>
    public const string DevBaseUrl = "https://dev-merchantapi.fonepay.com/convergent-merchant-web/api/merchant/merchantDetailsForThirdParty/";

    /// <summary>
    /// Root of the merchant API; the QR and status calls are relative to it
    /// (<c>thirdPartyDynamicQrDownload</c>, <c>thirdPartyDynamicQrGetStatus</c>).
    /// Defaults to the test server so a fresh setup can never move real money.
    /// </summary>
    public string BaseUrl { get; set; } = DevBaseUrl;

    /// <summary>Merchant code issued by Fonepay (e.g. "NBQM").</summary>
    public string? MerchantCode { get; set; }

    /// <summary>API username issued by Fonepay. A secret: env var only.</summary>
    public string? Username { get; set; }

    /// <summary>API password issued by Fonepay. A secret: env var only.</summary>
    public string? Password { get; set; }

    /// <summary>
    /// HMAC-SHA512 key from the merchant profile, used to sign every request.
    /// A secret: env var only, never appsettings and never sent to an app.
    /// </summary>
    public string? SecretKey { get; set; }

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(BaseUrl)
           && !string.IsNullOrWhiteSpace(MerchantCode)
           && !string.IsNullOrWhiteSpace(Username)
           && !string.IsNullOrWhiteSpace(Password)
           && !string.IsNullOrWhiteSpace(SecretKey);
}

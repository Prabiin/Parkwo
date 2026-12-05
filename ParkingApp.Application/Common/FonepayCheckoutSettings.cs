namespace ParkingApp.Application.Configuration;

/// <summary>
/// Fonepay Checkout (intent payments) for the rider app: the rider picks their
/// bank and the app opens that bank's app with the payment filled in. A
/// separate Fonepay product from the staff dynamic QR (<see cref="FonepaySettings"/>),
/// with its own login and its own signing: every request is signed with our
/// RSA private key (SHA256withRSA over the exact body), and Fonepay checks it
/// with the public key we registered with them.
/// <para>
/// Optional section: the gateway is registered only when every value is set.
/// Env vars: FonepayCheckout__BaseUrl, FonepayCheckout__Username,
/// FonepayCheckout__Password, FonepayCheckout__TerminalId,
/// FonepayCheckout__PrivateKey.
/// </para>
/// </summary>
public sealed class FonepayCheckoutSettings
{
    public const string SectionName = "FonepayCheckout";

    /// <summary>
    /// Fonepay's test server, as in their Postman collection. Their document
    /// shows https://uat-new-merchant-api.fonepay.com/api/merchant/third-party/v2/
    /// instead; set BaseUrl once Fonepay confirms which is right.
    /// </summary>
    public const string DevBaseUrl = "https://dev-external-gateway-new.fonepay.com/merchantThirdparty/api/merchant/third-party/v2/";

    /// <summary>
    /// Root of the v2 third-party API; calls are relative to it (<c>login</c>,
    /// <c>banks/list</c>, <c>generate-intent-qr</c>, <c>thirdPartyDynamicQrGetStatus</c>).
    /// </summary>
    public string BaseUrl { get; set; } = DevBaseUrl;

    /// <summary>API username issued by Fonepay. A secret: env var only.</summary>
    public string? Username { get; set; }

    /// <summary>API password issued by Fonepay. A secret: env var only.</summary>
    public string? Password { get; set; }

    /// <summary>Merchant terminal id (fonepay PAN, up to 16 digits) issued by Fonepay.</summary>
    public string? TerminalId { get; set; }

    /// <summary>
    /// Our RSA private key, PKCS#8, as Base64 on one line (PEM header lines
    /// are accepted too). Its public half is registered with Fonepay. A
    /// secret: env var only, never appsettings and never sent to an app.
    /// </summary>
    public string? PrivateKey { get; set; }

    public bool IsConfigured
        => !string.IsNullOrWhiteSpace(BaseUrl)
           && !string.IsNullOrWhiteSpace(Username)
           && !string.IsNullOrWhiteSpace(Password)
           && !string.IsNullOrWhiteSpace(TerminalId)
           && !string.IsNullOrWhiteSpace(PrivateKey);
}

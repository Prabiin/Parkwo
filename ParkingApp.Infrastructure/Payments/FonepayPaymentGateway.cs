using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Infrastructure.Payments;

/// <summary>
/// Fonepay merchant Dynamic QR API ("Merchant Integration through Device for
/// online QR"), for staff devices at the gate.
/// <para>
/// <see cref="InitiateAsync"/> asks Fonepay for a QR for one payment and
/// returns the QR text for the staff phone to draw. <see cref="LookupAsync"/>
/// asks Fonepay whether that QR was paid, so a walk-in settles on Fonepay's own
/// word instead of staff reading the rider's screen. Every request carries the
/// API login and an HMAC-SHA512 signature made with the merchant secret key,
/// which never leaves the server.
/// </para>
/// </summary>
public sealed class FonepayPaymentGateway(
    HttpClient httpClient,
    FonepaySettings settings,
    ILogger<FonepayPaymentGateway> logger) : IPaymentGateway
{
    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement.Clone();

    /// <summary>Fonepay's limit for the product number (prn) on a QR request.</summary>
    public const int PrnLength = 20;

    public const string UserAgent = "Parkwo/1.0";

    public PaymentGatewayEnum Gateway => PaymentGatewayEnum.Fonepay;

    public async Task<PaymentHandoffRequest> InitiateAsync(
        string reference,
        long amountPaisa,
        string description,
        PaymentFlowEnum flow,
        string? customerName,
        string? customerEmail,
        string? customerPhone,
        CancellationToken cancellationToken = default)
    {
        if (amountPaisa <= 0)
            throw new PaymentGatewayException("Amount must be greater than zero.");

        var prn = PrnFor(reference);
        var amount = FormatAmount(amountPaisa);
        var remarks1 = flow == PaymentFlowEnum.Overstay ? "ParkwoOverstay" : "ParkwoParking";
        var remarks2 = prn;

        var body = new Dictionary<string, string>
        {
            ["amount"] = amount,
            ["remarks1"] = remarks1,
            ["remarks2"] = remarks2,
            ["prn"] = prn,
            ["merchantCode"] = settings.MerchantCode!,
            ["dataValidation"] = Sign(settings.SecretKey!, amount, prn, settings.MerchantCode!, remarks1, remarks2),
            ["username"] = settings.Username!,
            ["password"] = settings.Password!
        };

        using var response = await PostAsync("thirdPartyDynamicQrDownload", body, cancellationToken);
        var json = await ReadJsonAsync(response, "QR request", cancellationToken);

        var ok = json.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True;
        var qr = json.TryGetProperty("qrMessage", out var q) && q.ValueKind == JsonValueKind.String ? q.GetString() : null;

        if (!response.IsSuccessStatusCode || !ok || string.IsNullOrWhiteSpace(qr))
        {
            var reason = ReasonFrom(json);
            logger.LogError(
                "Fonepay QR request failed for {Reference} (prn {Prn}, merchant {Merchant}): {Status}. Fonepay replied: {Reply}",
                reference, prn, settings.MerchantCode, (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay could not generate a QR ({(int)response.StatusCode}{(reason is null ? "" : $": {reason}")}).");
        }

        logger.LogInformation("Fonepay QR generated for {Reference} (prn {Prn}, NPR {Amount}).", reference, prn, amount);

        // The prn is the handle Fonepay knows this QR by, so it is what the
        // status lookup needs later.
        return new PaymentHandoffRequest(PaymentGatewayEnum.Fonepay, PaymentHandoffModeEnum.QrCode, qr!, prn);
    }

    /// <summary>
    /// Asks Fonepay whether the QR with this prn was paid. "success" settles,
    /// "failed" means the rider's payment did not go through, "pending" means
    /// nothing has happened yet (or is still in progress).
    /// </summary>
    public async Task<GatewayPaymentStatus> LookupAsync(string gatewayPaymentId, CancellationToken cancellationToken = default)
    {
        var prn = gatewayPaymentId;
        var body = new Dictionary<string, string>
        {
            ["prn"] = prn,
            ["merchantCode"] = settings.MerchantCode!,
            ["dataValidation"] = Sign(settings.SecretKey!, prn, settings.MerchantCode!),
            ["username"] = settings.Username!,
            ["password"] = settings.Password!
        };

        using var response = await PostAsync("thirdPartyDynamicQrGetStatus", body, cancellationToken);
        var json = await ReadJsonAsync(response, "status check", cancellationToken);

        var status = json.TryGetProperty("paymentStatus", out var s) && s.ValueKind == JsonValueKind.String
            ? s.GetString()
            : null;

        if (!response.IsSuccessStatusCode || status is null)
        {
            var reason = ReasonFrom(json);
            logger.LogWarning("Fonepay status check failed for prn {Prn}: {Status}. Fonepay replied: {Reply}",
                prn, (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay status check failed ({(int)response.StatusCode}{(reason is null ? "" : $": {reason}")}).");
        }

        var traceId = json.TryGetProperty("fonepayTraceId", out var t)
            ? t.ValueKind switch
            {
                JsonValueKind.Number => t.GetRawText(),
                JsonValueKind.String => t.GetString(),
                _ => null
            }
            : null;

        return MapStatus(status) switch
        {
            PaymentStatusEnum.Completed => new GatewayPaymentStatus(PaymentStatusEnum.Completed, traceId),
            var other => new GatewayPaymentStatus(other)
        };
    }

    /// <summary>Fonepay's paymentStatus word → our payment status.</summary>
    public static PaymentStatusEnum MapStatus(string? paymentStatus)
        => paymentStatus?.Trim().ToLowerInvariant() switch
        {
            "success" => PaymentStatusEnum.Completed,
            "failed" => PaymentStatusEnum.Failed,
            _ => PaymentStatusEnum.Initiated // "pending", or anything new: never settle on a guess
        };

    /// <summary>
    /// Our payment id compacted to Fonepay's 20-character prn: upper-case hex
    /// without dashes. Payment ids are time-ordered GUIDs, so the leading
    /// characters (timestamp + random bits) stay unique per payment.
    /// </summary>
    public static string PrnFor(string reference)
    {
        var compact = reference.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return compact.Length <= PrnLength ? compact : compact[..PrnLength];
    }

    /// <summary>Rupees as Fonepay wants them: digits, at most one ".", no trailing zeros (150, 150.5).</summary>
    public static string FormatAmount(long amountPaisa)
        => (amountPaisa / 100m).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// HMAC-SHA512 of the values joined with commas (not URL-encoded), keyed
    /// with the merchant secret, as lower-case hex — the "dataValidation" field.
    /// </summary>
    public static string Sign(string secretKey, params string[] values)
    {
        var message = string.Join(',', values);
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(secretKey), Encoding.UTF8.GetBytes(message));
        return Convert.ToHexStringLower(hash);
    }

    private async Task<HttpResponseMessage> PostAsync(
        string path, Dictionary<string, string> body, CancellationToken cancellationToken)
    {
        // Serialized up front so the request carries a Content-Length, and
        // with an explicit User-Agent (HttpClient sends none by default).
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd(UserAgent);

        return await httpClient.SendAsync(request, cancellationToken);
    }

    /// <summary>The first error text Fonepay put in its answer, trimmed for display.</summary>
    internal static string? ReasonFrom(JsonElement json)
    {
        foreach (var name in new[] { "message", "errorMessage", "error", "documentation" })
        {
            if (json.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                return Truncate(value.GetString()!.Trim(), 200);
            }
        }

        return null;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    private async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, string step, CancellationToken cancellationToken)
    {
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
            return EmptyObject;

        try
        {
            // Callers read properties, which throws on anything but an object.
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? document.RootElement.Clone()
                : EmptyObject;
        }
        catch (JsonException)
        {
            logger.LogError("Fonepay {Step} returned non-JSON ({Status}): {Body}",
                step, (int)response.StatusCode, Truncate(raw, 500));
            throw new PaymentGatewayException($"Fonepay {step} returned an unreadable response ({(int)response.StatusCode}).");
        }
    }
}

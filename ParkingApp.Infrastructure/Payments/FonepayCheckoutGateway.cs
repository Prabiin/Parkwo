using System.Globalization;
using System.Net;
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
/// The access token for the Fonepay Checkout API, shared across requests.
/// Fonepay does not say how long a token lives, so it is reused for a short,
/// safe window and refreshed early on a 401.
/// </summary>
public sealed class FonepayCheckoutTokenCache
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim gate = new(1, 1);
    private string? token;
    private DateTimeOffset expiresAt;

    public async Task<string> GetAsync(Func<CancellationToken, Task<string>> login, bool refresh, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (refresh || token is null || DateTimeOffset.UtcNow >= expiresAt)
            {
                token = await login(cancellationToken);
                expiresAt = DateTimeOffset.UtcNow + Lifetime;
            }

            return token;
        }
        finally
        {
            gate.Release();
        }
    }
}

/// <summary>
/// Fonepay Checkout (intent flow) for the rider app: the rider picks a bank,
/// the app opens that bank's app with the payment payload, and the server asks
/// Fonepay for the result.
/// <para>
/// Every call is signed: SHA256withRSA over the exact body bytes sent, with our
/// private key, Base64 in the <c>signature</c> header. The login also carries
/// HTTP Basic credentials; the other calls carry the bearer token it returns.
/// </para>
/// </summary>
public sealed class FonepayCheckoutGateway(
    HttpClient httpClient,
    FonepayCheckoutSettings settings,
    FonepayCheckoutTokenCache tokens,
    ILogger<FonepayCheckoutGateway> logger) : IPaymentGateway, IFonepayCheckoutBanks
{
    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement.Clone();

    /// <summary>Fonepay's limit for the reference label (our prn).</summary>
    public const int ReferenceLength = 30;

    /// <summary>Bill ids are kept short; Fonepay only says "not blank".</summary>
    public const int BillIdLength = 16;

    public const string UserAgent = "Parkwo/1.0";

    public PaymentGatewayEnum Gateway => PaymentGatewayEnum.FonepayCheckout;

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
        if (amountPaisa < 100)
            throw new PaymentGatewayException("Fonepay Checkout needs an amount of at least NPR 1.");

        var label = ReferenceFor(reference);
        var body = JsonSerializer.Serialize(new
        {
            amount = amountPaisa / 100m,
            billId = label[..BillIdLength],
            terminalId = settings.TerminalId,
            paymentMode = "QR",
            referenceLabel = label,
            qrType = "INTENT_QR"
        });

        using var response = await SendAuthorizedAsync(HttpMethod.Post, "generate-intent-qr", body, null, cancellationToken);
        var json = await ReadJsonAsync(response, "payment request", cancellationToken);

        var payload = StringOf(json, "qrMessage") ?? StringOf(json, "qrString");
        if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(payload))
        {
            logger.LogError("Fonepay Checkout payment request failed for {Reference} (label {Label}): {Status}. Fonepay replied: {Reply}",
                reference, label, (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay could not start the payment ({(int)response.StatusCode}{Suffix(ReasonFrom(json))}).");
        }

        logger.LogInformation("Fonepay Checkout payment started for {Reference} (label {Label}, NPR {Amount}).",
            reference, label, amountPaisa / 100m);

        // The reference label is what the status check asks about later.
        return new PaymentHandoffRequest(PaymentGatewayEnum.FonepayCheckout, PaymentHandoffModeEnum.DeepLink, payload!, label);
    }

    public async Task<GatewayPaymentStatus> LookupAsync(string gatewayPaymentId, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.Serialize(new
        {
            terminalId = settings.TerminalId,
            referenceLabel = gatewayPaymentId
        });

        using var response = await SendAuthorizedAsync(HttpMethod.Post, "thirdPartyDynamicQrGetStatus", body, null, cancellationToken);
        var json = await ReadJsonAsync(response, "status check", cancellationToken);
        var status = StringOf(json, "paymentStatus");

        if (!response.IsSuccessStatusCode || status is null)
        {
            logger.LogWarning("Fonepay Checkout status check failed for {Label}: {Status}. Fonepay replied: {Reply}",
                gatewayPaymentId, (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay status check failed ({(int)response.StatusCode}{Suffix(ReasonFrom(json))}).");
        }

        var mapped = FonepayPaymentGateway.MapStatus(status);
        if (mapped != PaymentStatusEnum.Completed)
            return new GatewayPaymentStatus(mapped);

        var traceId = json.TryGetProperty("fonepayTraceId", out var t)
            ? t.ValueKind switch
            {
                JsonValueKind.Number => t.GetRawText(),
                JsonValueKind.String => t.GetString(),
                _ => null
            }
            : null;

        // The amount Fonepay says was asked for, so the settlement can refuse
        // a mismatch instead of trusting the status word alone.
        return new GatewayPaymentStatus(PaymentStatusEnum.Completed, traceId, PaisaFrom(StringOf(json, "requestedAmount")));
    }

    public async Task<IReadOnlyList<FonepayCheckoutBank>> GetBanksAsync(string? mobileNumber, CancellationToken cancellationToken = default)
    {
        var headers = new Dictionary<string, string> { ["paymentMode"] = "INTENT" };
        if (LocalMobile(mobileNumber) is { } mobile)
            headers["mobileNo"] = mobile;

        // A GET has no body, so the signature is over the empty string.
        using var response = await SendAuthorizedAsync(HttpMethod.Get, "banks/list", null, headers, cancellationToken);
        var json = await ReadJsonAsync(response, "bank list", cancellationToken);

        if (!response.IsSuccessStatusCode
            || !json.TryGetProperty("bankDetails", out var list)
            || list.ValueKind != JsonValueKind.Array)
        {
            logger.LogWarning("Fonepay Checkout bank list failed: {Status}. Fonepay replied: {Reply}",
                (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay bank list is unavailable ({(int)response.StatusCode}{Suffix(ReasonFrom(json))}).");
        }

        var banks = new List<FonepayCheckoutBank>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var name = StringOf(item, "bankName");
            var code = StringOf(item, "bankCode");
            var scheme = StringOf(item, "intentScheme");

            // A bank without a scheme cannot be opened, so it is not offered.
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(scheme))
                continue;

            banks.Add(new FonepayCheckoutBank(name, code, StringOf(item, "bankIcon"), StringOf(item, "packageName"), scheme));
        }

        return banks;
    }

    /// <summary>
    /// Our payment id as Fonepay's reference label: upper-case hex, no dashes,
    /// cut to 30 characters (alphanumeric only, unique per payment).
    /// </summary>
    public static string ReferenceFor(string reference)
    {
        var compact = reference.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return compact.Length <= ReferenceLength ? compact : compact[..ReferenceLength];
    }

    /// <summary>
    /// SHA256withRSA (PKCS#1 v1.5) of the payload's UTF-8 bytes with a PKCS#8
    /// private key, Base64 — the <c>signature</c> header.
    /// </summary>
    public static string Sign(string privateKey, string payload)
    {
        using var rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(Convert.FromBase64String(KeyBody(privateKey)), out _);
        return Convert.ToBase64String(
            rsa.SignData(Encoding.UTF8.GetBytes(payload), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    /// <summary>
    /// Throws if the configured key cannot sign, so a bad key fails at startup
    /// rather than on a rider's first payment.
    /// </summary>
    public static void EnsureUsableKey(string privateKey)
    {
        try
        {
            Sign(privateKey, "{}");
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new InvalidOperationException(
                "FonepayCheckout:PrivateKey is not a usable PKCS#8 RSA private key (Base64, one line).", ex);
        }
    }

    /// <summary>The Base64 body of a key given bare or with PEM header lines.</summary>
    internal static string KeyBody(string key)
    {
        var lines = key.Replace("\\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !l.StartsWith("-----", StringComparison.Ordinal));
        return string.Concat(lines).Replace(" ", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// A Nepali mobile number as its 10 local digits (+977 98… → 98…), or null
    /// when there is nothing usable — the header is optional, so it is left out.
    /// </summary>
    public static string? LocalMobile(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        if (digits.Length > 10 && digits.StartsWith("977", StringComparison.Ordinal))
            digits = digits[3..];

        return digits.Length == 10 ? digits : null;
    }

    /// <summary>"Bearer abc" or "abc" → "abc".</summary>
    public static string? StripScheme(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var trimmed = token.Trim();
        return trimmed.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? trimmed[7..].Trim()
            : trimmed;
    }

    private async Task<string> LoginAsync(CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new { username = settings.Username, password = settings.Password });
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.Username}:{settings.Password}"));

        using var request = Build(HttpMethod.Post, "login", body, null);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var json = await ReadJsonAsync(response, "login", cancellationToken);
        var token = StripScheme(StringOf(json, "accessToken"));

        if (!response.IsSuccessStatusCode || token is null)
        {
            logger.LogError("Fonepay Checkout login failed: {Status}. Fonepay replied: {Reply}",
                (int)response.StatusCode, Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay login failed ({(int)response.StatusCode}{Suffix(ReasonFrom(json))}).");
        }

        return token;
    }

    /// <summary>Sends with the bearer token; on a 401 logs in again once and retries.</summary>
    private async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpMethod method,
        string path,
        string? body,
        IReadOnlyDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var token = await tokens.GetAsync(LoginAsync, refresh: attempt > 0, cancellationToken);

            using var request = Build(method, path, body, headers);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized || attempt > 0)
                return response;

            response.Dispose();
        }
    }

    private HttpRequestMessage Build(HttpMethod method, string path, string? body, IReadOnlyDictionary<string, string>? headers)
    {
        var request = new HttpRequestMessage(method, path);

        // Signed over exactly the bytes that are sent.
        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        request.Headers.TryAddWithoutValidation("signature", Sign(settings.PrivateKey!, body ?? string.Empty));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.ParseAdd(UserAgent);

        if (headers is not null)
        {
            foreach (var (name, value) in headers)
                request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }

    private static string? StringOf(JsonElement json, string name)
        => json.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long? PaisaFrom(string? rupees)
        => decimal.TryParse(rupees, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? (long)Math.Round(value * 100m, MidpointRounding.AwayFromZero)
            : null;

    /// <summary>Fonepay's error text: a plain message, or the first field error.</summary>
    internal static string? ReasonFrom(JsonElement json)
    {
        if (json.TryGetProperty("message", out var message))
        {
            if (message.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(message.GetString()))
                return Truncate(message.GetString()!.Trim(), 200);

            if (message.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in message.EnumerateObject())
                {
                    if (field.Value.ValueKind == JsonValueKind.String)
                        return Truncate($"{field.Name}: {field.Value.GetString()}", 200);
                }
            }
        }

        return FonepayPaymentGateway.ReasonFrom(json);
    }

    private static string Suffix(string? reason) => reason is null ? "" : $": {reason}";

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    private async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, string step, CancellationToken cancellationToken)
    {
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
            return EmptyObject;

        try
        {
            using var document = JsonDocument.Parse(raw);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? document.RootElement.Clone()
                : EmptyObject;
        }
        catch (JsonException)
        {
            logger.LogError("Fonepay Checkout {Step} returned non-JSON ({Status}): {Body}",
                step, (int)response.StatusCode, Truncate(raw, 500));
            throw new PaymentGatewayException(
                $"Fonepay {step} returned an unreadable response ({(int)response.StatusCode}).");
        }
    }
}

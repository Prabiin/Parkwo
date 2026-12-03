using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Infrastructure.Payments;

/// <summary>
/// Fonepay dynamic QR for staff devices, through the FoneBiz corporate API.
/// <para>
/// One <see cref="InitiateAsync"/> = log in (when no valid token is cached)
/// + generate the QR; the QR string goes back as the payload for the staff
/// phone to draw. Fonepay has no sandbox and these APIs give no payment
/// status, so nothing here settles a payment: staff confirm with the existing
/// verify button once the rider's app shows it paid.
/// </para>
/// </summary>
public sealed class FonepayPaymentGateway(
    HttpClient httpClient,
    FonepaySettings settings,
    FonepayTokenCache tokens,
    ILogger<FonepayPaymentGateway> logger) : IPaymentGateway
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement.Clone();

    public const string UserAgent = "Parkwo/1.0";

    /// <summary>Kept short: it shows on the merchant's transaction list and slip.</summary>
    public const int RemarksLength = 12;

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

        var remarks = RemarksFor(reference);
        var body = new Dictionary<string, object>
        {
            // Rupees, not paisa: Fonepay's amount is the NPR figure the rider pays.
            ["amount"] = ToRupees(amountPaisa),
            ["remarks"] = remarks,
            ["subMerchantId"] = settings.SubMerchantId,
            ["terminalId"] = settings.TerminalId
        };

        var path = $"api/v1/merchant-collection/linked-merchants/{settings.LinkedMerchantId}/qr/dynamic";

        // A cached token can be revoked or expire early (another FoneBiz login,
        // a password change): on 401 log in once more and retry, then give up.
        using var response = await SendWithTokenAsync(path, body, cancellationToken);
        var json = await ReadJsonAsync(response, "dynamic QR", cancellationToken);

        var ok = json.TryGetProperty("isSuccess", out var isSuccess) && isSuccess.ValueKind == JsonValueKind.True;
        var data = json.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object ? d : default;
        var qr = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("qrMessage", out var q) ? q.GetString() : null;

        if (!response.IsSuccessStatusCode || !ok || string.IsNullOrWhiteSpace(qr))
        {
            var message = ReasonFrom(json);
            logger.LogError("Fonepay dynamic QR failed for {Reference}: {Status} {Message}",
                reference, (int)response.StatusCode, message);
            throw new PaymentGatewayException(
                $"Fonepay could not generate a QR ({(int)response.StatusCode}{(message is null ? "" : $": {message}")}).");
        }

        logger.LogInformation("Fonepay QR generated for {Reference} (remarks {Remarks}, NPR {Amount}).",
            reference, remarks, ToRupees(amountPaisa));

        // Our payment id is the handle: unique, and what the remarks are cut
        // from, so a Fonepay statement line can be traced back to the payment.
        return new PaymentHandoffRequest(
            PaymentGatewayEnum.Fonepay,
            PaymentHandoffModeEnum.QrCode,
            qr!,
            reference);
    }

    /// <summary>
    /// The FoneBiz APIs report no payment status, so there is nothing to look
    /// up: the attempt stays Initiated until staff verify it. Anything that
    /// asks (e.g. the stale-overstay refresh) therefore leaves it alone.
    /// </summary>
    public Task<GatewayPaymentStatus> LookupAsync(string gatewayPaymentId, CancellationToken cancellationToken = default)
        => Task.FromResult(new GatewayPaymentStatus(PaymentStatusEnum.Initiated));

    /// <summary>First characters of our payment id, upper-case, no dashes.</summary>
    public static string RemarksFor(string reference)
    {
        var compact = reference.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return compact.Length <= RemarksLength ? compact : compact[..RemarksLength];
    }

    public static decimal ToRupees(long amountPaisa) => amountPaisa / 100m;

    private async Task<HttpResponseMessage> SendWithTokenAsync(
        string path, object body, CancellationToken cancellationToken)
    {
        var token = await tokens.GetAsync(LoginAsync, cancellationToken);
        var response = await PostAsync(path, body, token, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;

        response.Dispose();
        tokens.Invalidate(token);
        token = await tokens.GetAsync(LoginAsync, cancellationToken);
        return await PostAsync(path, body, token, cancellationToken);
    }

    private async Task<HttpResponseMessage> PostAsync(
        string path, object body, string? bearer, CancellationToken cancellationToken)
    {
        // Serialized up front so the request carries a Content-Length.
        // JsonContent streams the body (Transfer-Encoding: chunked), which the
        // FoneBiz gateway does not accept and answers with a bare 500.
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, Json), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        // HttpClient sends no User-Agent by default. The same login from Postman
        // (which sends one) succeeds while ours got a bare 500 "Error", so we
        // always identify ourselves rather than rely on FoneBiz tolerating it.
        request.Headers.UserAgent.ParseAdd(UserAgent);

        // The FoneBiz API only answers requests that look like they come from
        // its own web portal.
        var origin = settings.PortalOrigin.TrimEnd('/');
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Headers.Referrer = new Uri(origin + "/");

        // Login returns "BEARER <token>"; the QR API wants "Bearer <token>".
        if (bearer is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

        return await httpClient.SendAsync(request, cancellationToken);
    }

    private async Task<FonepayToken> LoginAsync(CancellationToken cancellationToken)
    {
        var body = new
        {
            emailOrUsername = settings.Username,
            password = settings.Password,
            clientCode = settings.ClientCode,
            corporateCode = settings.CorporateCode
        };

        using var response = await PostAsync("auth/authentication/corporate-login", body, null, cancellationToken);
        var json = await ReadJsonAsync(response, "login", cancellationToken);

        var raw = json.TryGetProperty("accessToken", out var t) ? t.GetString() : null;
        var token = StripScheme(raw);

        if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(token))
        {
            // Never log the request: it carries the password. Fonepay's own
            // answer is safe to pass on, and it is what says *why* (wrong
            // corporate code, locked user, …).
            // FoneBiz often answers just "message": "Error", with the real cause
            // in a code or an errors list, so the whole reply is logged (it is
            // Fonepay's answer, not our request, and holds no password).
            var reason = ReasonFrom(json);
            var code = CodeFrom(json);
            logger.LogError(
                "Fonepay login failed for user {User}, corporate {Corporate}, client {Client}: {Status}. Fonepay replied: {Reply}",
                settings.Username, settings.CorporateCode, settings.ClientCode, (int)response.StatusCode,
                Truncate(json.GetRawText(), 2000));
            throw new PaymentGatewayException(
                $"Fonepay login failed ({(int)response.StatusCode}"
                + (reason is null ? "" : $": {reason}")
                + (code is null ? "" : $", code {code}")
                + ").");
        }

        var lifetime = json.TryGetProperty("expireTime", out var e) && e.TryGetInt32(out var seconds) && seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : TimeSpan.FromMinutes(30);

        return new FonepayToken(token, DateTimeOffset.UtcNow + lifetime);
    }

    /// <summary>The first error text Fonepay put in its answer, trimmed for display.</summary>
    internal static string? ReasonFrom(JsonElement json)
    {
        foreach (var name in new[] { "message", "errorMessage", "error", "detail", "title" })
        {
            if (json.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                var text = value.GetString()!.Trim();
                return text.Length <= 200 ? text : text[..200];
            }
        }

        return null;
    }

    /// <summary>Fonepay's error code, if its answer carries one.</summary>
    internal static string? CodeFrom(JsonElement json)
    {
        foreach (var name in new[] { "code", "errorCode", "status" })
        {
            if (!json.TryGetProperty(name, out var value))
                continue;

            var text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(text))
                return Truncate(text.Trim(), 50);
        }

        return null;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    /// <summary>"BEARER abc" / "Bearer abc" / "abc" → "abc".</summary>
    public static string? StripScheme(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? trimmed["Bearer ".Length..].Trim()
            : trimmed;
    }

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
            logger.LogError("Fonepay {Step} returned non-JSON ({Status}).", step, (int)response.StatusCode);
            throw new PaymentGatewayException($"Fonepay {step} returned an unreadable response ({(int)response.StatusCode}).");
        }
    }
}

public sealed record FonepayToken(string Value, DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Holds the FoneBiz access token across requests (it lives ~8.6 hours), so
/// most QR requests skip the login round-trip. Singleton; one login at a time.
/// </summary>
public sealed class FonepayTokenCache
{
    // Renew a little early so a token never expires between check and use.
    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim gate = new(1, 1);
    private FonepayToken? current;

    public async Task<string> GetAsync(
        Func<CancellationToken, Task<FonepayToken>> login, CancellationToken cancellationToken)
    {
        if (current is { } cached && cached.ExpiresAtUtc - Margin > DateTimeOffset.UtcNow)
            return cached.Value;

        await gate.WaitAsync(cancellationToken);
        try
        {
            if (current is { } again && again.ExpiresAtUtc - Margin > DateTimeOffset.UtcNow)
                return again.Value;

            current = await login(cancellationToken);
            return current.Value;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Drops the token if it is still the one that was rejected.</summary>
    public void Invalidate(string rejected)
    {
        if (current?.Value == rejected)
            current = null;
    }
}

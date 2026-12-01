using System.Text.Json;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;

namespace ParkingApp.Infrastructure.Sms;

public sealed class NestSmsClient(
    HttpClient httpClient,
    NestSmsSettings settings,
    ILogger<NestSmsClient> logger) : INestSmsClient
{
    public async Task<NestSmsResponse> PostAsync(
        string path,
        IReadOnlyDictionary<string, object?> payload,
        CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(payload);
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        return await SendAsync(HttpMethod.Post, path, content, cancellationToken);
    }

    public async Task<NestSmsResponse> GetAsync(
        string path,
        IReadOnlyDictionary<string, string?>? query = null,
        CancellationToken cancellationToken = default)
    {
        var relativePath = SafePath(path);
        if (query is { Count: > 0 })
        {
            var pairs = query
                .Where(p => p.Value is not null)
                .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}");
            relativePath += "?" + string.Join("&", pairs);
        }

        return await SendAsync(HttpMethod.Get, relativePath, null, cancellationToken, pathAlreadyValidated: true);
    }

    private async Task<NestSmsResponse> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken,
        bool pathAlreadyValidated = false)
    {
        // One key for every call: OTP delivery and the BackOffice console use
        // the same NestSMS account. The key's prefix says which kind it is.
        var key = settings.ApiKey;
        var keyRole = NestSmsSettings.KeyTypeOf(key);

        if (string.IsNullOrWhiteSpace(key))
        {
            return Failure(503, "NestSMS API key is not configured (Sms:NestSms:ApiKey).", keyRole);
        }

        var relativePath = pathAlreadyValidated ? path : SafePath(path);
        using var request = new HttpRequestMessage(method, relativePath);
        request.Headers.Add("X-API-Key", key);
        if (content is not null)
            request.Content = content;

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            return await ReadAsync(response, keyRole, cancellationToken);
        }
        catch (TaskCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "NestSMS {Method} {Path} failed.", method, relativePath);
            return Failure(502, $"NestSMS request failed: {ex.Message}", keyRole);
        }
    }

    private static async Task<NestSmsResponse> ReadAsync(
        HttpResponseMessage response,
        string keyRole,
        CancellationToken cancellationToken)
    {
        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(raw))
            return Failure((int)response.StatusCode, "NestSMS returned an empty response.", keyRole);

        JsonElement body;
        try
        {
            using var document = JsonDocument.Parse(raw);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            body = JsonSerializer.SerializeToElement(raw);
        }

        return new NestSmsResponse((int)response.StatusCode, body, keyRole);
    }

    private static NestSmsResponse Failure(int statusCode, string error, string keyRole)
        => new(statusCode, JsonSerializer.SerializeToElement(new { success = false, error }), keyRole);

    private static string SafePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)
            || path.StartsWith('/')
            || path.Contains("..", StringComparison.Ordinal)
            || path.Contains('?', StringComparison.Ordinal)
            || path.Contains('#', StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid NestSMS path.", nameof(path));
        }

        return path.Trim();
    }
}

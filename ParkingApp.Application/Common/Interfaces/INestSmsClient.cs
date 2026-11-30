using System.Text.Json;

namespace ParkingApp.Application.Common.Interfaces;

public sealed record NestSmsResponse(
    int StatusCode,
    JsonElement Body,
    string KeyRole)
{
    public bool IsSuccess
        => StatusCode is >= 200 and < 300
           && Body.ValueKind == JsonValueKind.Object
           && Body.TryGetProperty("success", out var success)
           && success.ValueKind == JsonValueKind.True;

    public string? Error
    {
        get
        {
            if (Body.ValueKind != JsonValueKind.Object)
                return Body.ValueKind == JsonValueKind.String ? Body.GetString() : null;

            if (TryString("error") is { } error)
                return error;

            if (TryString("message") is { } message && !IsSuccess)
                return message;

            return null;
        }
    }

    public string? Code => Body.ValueKind == JsonValueKind.Object ? TryString("code") : null;

    private string? TryString(string name)
        => Body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

public interface INestSmsClient
{
    Task<NestSmsResponse> PostAsync(
        string path,
        IReadOnlyDictionary<string, object?> payload,
        bool useConsoleKey,
        CancellationToken cancellationToken = default);

    Task<NestSmsResponse> GetAsync(
        string path,
        bool useConsoleKey,
        IReadOnlyDictionary<string, string?>? query = null,
        CancellationToken cancellationToken = default);
}

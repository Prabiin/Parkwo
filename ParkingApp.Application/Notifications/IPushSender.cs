namespace ParkingApp.Application.Notifications;

public sealed record PushMessage(
    string Title,
    string Body,
    IReadOnlyDictionary<string, string> Data);

/// <param name="SuccessCount">Devices FCM accepted the message for.</param>
/// <param name="InvalidTokens">Tokens FCM says are gone (app uninstalled, token rotated); the caller deletes them.</param>
/// <param name="Error">A failure that is worth retrying (network, FCM outage), or null.</param>
public sealed record PushSendResult(
    int SuccessCount,
    IReadOnlyList<string> InvalidTokens,
    string? Error);

/// <summary>Delivers one message to a set of device tokens. Firebase in production, a logger locally.</summary>
public interface IPushSender
{
    Task<PushSendResult> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default);
}

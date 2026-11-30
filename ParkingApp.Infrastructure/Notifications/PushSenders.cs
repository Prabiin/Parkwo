using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Notifications;

namespace ParkingApp.Infrastructure.Notifications;

/// <summary>
/// Firebase settings. Give the service-account key either inline
/// (<see cref="CredentialsJson"/>, env var <c>Firebase__CredentialsJson</c> — the
/// whole JSON file's content) or as a file path (<see cref="CredentialsPath"/>).
/// With neither, pushes are only logged.
/// </summary>
public sealed class FirebaseSettings
{
    public const string SectionName = "Firebase";

    public string? CredentialsJson { get; set; }

    public string? CredentialsPath { get; set; }

    /// <summary>Optional; read from the key file when not set.</summary>
    public string? ProjectId { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CredentialsJson) || !string.IsNullOrWhiteSpace(CredentialsPath);
}

/// <summary>Sends through Firebase Cloud Messaging, one multicast call per recipient.</summary>
public sealed class FirebasePushSender : IPushSender
{
    // FCM's limit for one multicast request.
    private const int MaxTokensPerCall = 500;

    private readonly FirebaseMessaging messaging;

    public FirebasePushSender(FirebaseSettings settings)
    {
        var json = !string.IsNullOrWhiteSpace(settings.CredentialsJson)
            ? settings.CredentialsJson
            : File.ReadAllText(settings.CredentialsPath!);

        var credential = CredentialFactory.FromJson<ServiceAccountCredential>(json).ToGoogleCredential();

        // A named app, so this never collides with a default app created elsewhere.
        var app = FirebaseApp.GetInstance("parkwo")
                  ?? FirebaseApp.Create(new AppOptions { Credential = credential, ProjectId = settings.ProjectId }, "parkwo");

        messaging = FirebaseMessaging.GetMessaging(app);
    }

    public async Task<PushSendResult> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default)
    {
        var success = 0;
        var invalid = new List<string>();
        var tokenResults = new Dictionary<string, bool>();
        string? error = null;

        foreach (var chunk in tokens.Chunk(MaxTokensPerCall))
        {
            // The apps register FCM registration tokens (firebase_messaging
            // getToken()), which is what Tokens takes. The SDK now prefers
            // Fids (Firebase installation IDs) — a different identifier we
            // don't collect — so the obsolete warning is expected here.
#pragma warning disable CS0618
            var multicast = new MulticastMessage
            {
                Tokens = chunk,
#pragma warning restore CS0618
                Notification = new FirebaseAdmin.Messaging.Notification { Title = message.Title, Body = message.Body },
                Data = message.Data,
                // High priority so a "rider arriving" alert wakes a dozing gate phone.
                Android = new AndroidConfig
                {
                    Priority = Priority.High,
                    Notification = new AndroidNotification { Sound = "default" }
                },
                Apns = new ApnsConfig { Aps = new Aps { Sound = "default" } }
            };

            BatchResponse response;
            try
            {
                response = await messaging.SendEachForMulticastAsync(multicast, cancellationToken);
            }
            catch (FirebaseMessagingException ex)
            {
                error ??= ex.Message;
                foreach (var token in chunk)
                    tokenResults[token] = false;
                continue;
            }

            success += response.SuccessCount;

            for (var i = 0; i < response.Responses.Count; i++)
            {
                var result = response.Responses[i];
                tokenResults[chunk[i]] = result.IsSuccess;

                if (result.IsSuccess)
                    continue;

                if (IsDeadToken(result.Exception))
                    invalid.Add(chunk[i]);
                else
                    error ??= result.Exception?.Message ?? "Unknown FCM error.";
            }
        }

        return new PushSendResult(success, invalid, error, tokenResults);
    }

    /// <summary>The app was uninstalled, the token rotated, or it was never a valid token.</summary>
    private static bool IsDeadToken(FirebaseMessagingException? ex)
        => ex?.MessagingErrorCode is MessagingErrorCode.Unregistered
               or MessagingErrorCode.SenderIdMismatch
           || (ex?.MessagingErrorCode is MessagingErrorCode.InvalidArgument
               && ex.Message.Contains("registration token", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Local development: logs what would have been pushed.</summary>
public sealed class ConsolePushSender(ILogger<ConsolePushSender> logger) : IPushSender
{
    public Task<PushSendResult> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[push → {Count} device(s)] {Title}: {Body} {@Data}",
            tokens.Count, message.Title, message.Body, message.Data);
        return Task.FromResult(new PushSendResult(tokens.Count, [], null,
            tokens.Distinct().ToDictionary(t => t, _ => true)));
    }
}

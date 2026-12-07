using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Features.Shared;

public static class AuthDbHelper
{
    public static string GenerateOtpCode()
        => RandomNumberGenerator.GetInt32(100000, 999999).ToString();

    public static bool IsProfileComplete(User user)
        // Profile picture is optional: a profile counts as complete without one.
        // Gender + DOB are mandatory onboarding fields (enforced by UpdateProfileCommand).
        => !string.IsNullOrWhiteSpace(user.FullName)
           && !string.IsNullOrWhiteSpace(user.Email)
           && user.Gender.HasValue
           && user.DateOfBirth.HasValue;

    public static async Task CancelPendingOtpsAsync(
        IApplicationDbContext dbContext,
        string phoneNumber,
        OtpTypeEnum purpose,
        CancellationToken cancellationToken)
    {
        var pendingOtps = await dbContext.Otps
            .Where(o => o.PhoneNumber == phoneNumber
                        && o.Purpose == purpose
                        && o.Status == OtpStatusEnum.Pending)
            .ToListAsync(cancellationToken);

        foreach (var otp in pendingOtps)
            otp.Cancel();
    }

    /// <summary>Revoke reason for a refresh token whose device was replaced by a newer login.</summary>
    public const string SignedInElsewhereReason = "Signed in on another device";

    /// <summary>Revoke reason for a refresh token exchanged for a new one.</summary>
    public const string RotatedReason = "Rotated";

    /// <summary>What a signed-out device is told, on any request or refresh.</summary>
    public const string SignedInElsewhereMessage =
        "You were signed out because your account was signed in on another device.";

    /// <summary>
    /// Single-device sign-in: starts a new session for the rider and cuts off
    /// every other device — their refresh tokens are revoked (they cannot get
    /// new access tokens) and their push registrations are removed (they stop
    /// receiving notifications). Their current access token is refused by the
    /// session check on the next request. The new device registers its own
    /// push token after this login.
    /// </summary>
    public static async Task StartSingleDeviceSessionAsync(
        IApplicationDbContext dbContext,
        User user,
        CancellationToken cancellationToken)
    {
        user.StartNewSession();

        await RevokeAllUserTokensAsync(dbContext, user.Id, SignedInElsewhereReason, cancellationToken);

        await dbContext.PushDevices
            .Where(d => d.UserId == user.Id)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Whether an access token's session id is still the rider's current one.
    /// A rider with no session yet (never signed in since this shipped)
    /// accepts any token; after that, only the current session's.
    /// </summary>
    public static bool IsCurrentSession(string? tokenSessionId, Guid? currentSessionId)
        => currentSessionId is null
           || (Guid.TryParse(tokenSessionId, out var sid) && sid == currentSessionId.Value);

    public static async Task RevokeAllUserTokensAsync(
        IApplicationDbContext dbContext,
        Guid userId,
        string reason,
        CancellationToken cancellationToken)
    {
        var activeTokens = await dbContext.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > DateTimeOffset.UtcNow)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
            token.Revoke(reason);
    }
}
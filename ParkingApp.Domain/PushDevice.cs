using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// One Firebase Cloud Messaging registration token: an install of the rider
/// app (<see cref="UserId"/>) or of the staff app (<see cref="StaffId"/>).
/// Exactly one of the two is set.
/// <para>
/// The token is unique: a phone that signs out of one account and into
/// another re-registers the same token, which moves it to the new owner so
/// the previous account's notifications stop reaching that phone. Tokens FCM
/// reports as no longer valid are deleted by the dispatcher.
/// </para>
/// </summary>
public class PushDevice : AuditableEntity
{
    public Guid? UserId { get; set; }

    public Guid? StaffId { get; set; }

    public string Token { get; set; } = default!;

    public DevicePlatformEnum Platform { get; set; }

    public string? DeviceName { get; set; }

    /// <summary>Last time the app re-registered this token; stale tokens can be pruned by it.</summary>
    public DateTimeOffset LastSeenAtUtc { get; set; }

    public void AssignTo(Guid? userId, Guid? staffId, DevicePlatformEnum platform, string? deviceName, DateTimeOffset nowUtc)
    {
        UserId = userId;
        StaffId = staffId;
        Platform = platform;
        DeviceName = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName.Trim();
        LastSeenAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}

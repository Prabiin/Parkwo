using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// A message to one rider/owner (<see cref="UserId"/>) or one gate staff
/// member (<see cref="StaffId"/>). The row is both the in-app inbox entry and
/// the push outbox: it is written in the same transaction as the change it
/// announces, and the notification job later delivers it through FCM. So a
/// booking that rolls back never announces itself, and a push that fails to
/// deliver still shows up in the inbox.
/// </summary>
public class Notification : AuditableEntity
{
    public const int MaxPushAttempts = 3;

    public Guid? UserId { get; private set; }

    public Guid? StaffId { get; private set; }

    /// <summary>Set for rows fanned out by a BackOffice campaign, so the
    /// dispatcher can multicast them together and a retry can skip recipients
    /// that already have the message.</summary>
    public Guid? CampaignId { get; private set; }

    public NotificationTypeEnum Type { get; private set; }

    public string Title { get; private set; } = default!;

    public string Body { get; private set; } = default!;

    /// <summary>
    /// Flat string key/values (FCM data messages only carry strings), e.g.
    /// <c>{"bookingId":"…"}</c>, stored as JSON. The app uses them to deep-link.
    /// </summary>
    public string? DataJson { get; private set; }

    public DateTimeOffset? ReadAtUtc { get; private set; }

    public PushStatusEnum PushStatus { get; private set; }

    public int PushAttempts { get; private set; }

    public DateTimeOffset? PushAttemptedAtUtc { get; private set; }

    /// <summary>Which dispatcher run claimed this row, so two job instances never send it twice.</summary>
    public Guid? PushClaimId { get; private set; }

    public string? PushError { get; private set; }

    private Notification() { }

    public static Notification ForUser(Guid userId, NotificationTypeEnum type, string title, string body, string? dataJson, DateTimeOffset nowUtc, Guid? campaignId = null)
        => Create(userId, null, type, title, body, dataJson, nowUtc, campaignId);

    public static Notification ForStaff(Guid staffId, NotificationTypeEnum type, string title, string body, string? dataJson, DateTimeOffset nowUtc, Guid? campaignId = null)
        => Create(null, staffId, type, title, body, dataJson, nowUtc, campaignId);

    private static Notification Create(Guid? userId, Guid? staffId, NotificationTypeEnum type, string title, string body, string? dataJson, DateTimeOffset nowUtc, Guid? campaignId = null)
        => new()
        {
            UserId = userId,
            StaffId = staffId,
            CampaignId = campaignId,
            Type = type,
            Title = title,
            Body = body,
            DataJson = dataJson,
            PushStatus = PushStatusEnum.Pending,
            CreatedAtUtc = nowUtc
        };

    public bool IsRead => ReadAtUtc is not null;

    public void MarkRead(DateTimeOffset nowUtc)
    {
        ReadAtUtc ??= nowUtc;
    }

    /// <summary>FCM accepted the message for at least one of the recipient's devices.</summary>
    public void MarkPushSent(DateTimeOffset nowUtc)
    {
        PushStatus = PushStatusEnum.Sent;
        PushAttempts++;
        PushAttemptedAtUtc = nowUtc;
        PushClaimId = null;
        PushError = null;
    }

    /// <summary>The recipient has no registered device. Final: the inbox still has it.</summary>
    public void MarkNoDevices(DateTimeOffset nowUtc)
    {
        PushStatus = PushStatusEnum.NoDevices;
        PushAttemptedAtUtc = nowUtc;
        PushClaimId = null;
    }

    /// <summary>
    /// A delivery attempt failed. Retried on a later run until
    /// <see cref="MaxPushAttempts"/>, then left as Failed.
    /// </summary>
    public void MarkPushFailed(string error, DateTimeOffset nowUtc)
    {
        PushAttempts++;
        PushAttemptedAtUtc = nowUtc;
        PushClaimId = null;
        PushError = error.Length > 500 ? error[..500] : error;
        PushStatus = PushAttempts >= MaxPushAttempts ? PushStatusEnum.Failed : PushStatusEnum.Pending;
    }
}

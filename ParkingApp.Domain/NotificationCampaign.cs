using ParkingApp.Domain.Common.Base;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Domain;

/// <summary>
/// A BackOffice broadcast: one piece of copy addressed to a segment or to an
/// explicit list of recipients. The campaign row is the control panel; the job
/// fans it out into one <see cref="Notification"/> per recipient (the in-app
/// inbox entry and the push outbox) and tracks progress here.
/// <para>
/// Scheduled campaigns stay Draft-like (Scheduled) until their time arrives;
/// an immediate campaign has no scheduled time and is sent on the next job
/// tick. Send transitions are protected by a row-version token so two job
/// instances cannot fan out the same campaign twice.
/// </para>
/// </summary>
public class NotificationCampaign : AuditableEntity
{
    public const int MaxTitleLength = 150;
    public const int MaxBodyLength = 500;
    public const int MaxDataLength = 2000;

    public string Title { get; private set; } = default!;
    public string Body { get; private set; } = default!;

    /// <summary>Flat string data for FCM deep links, stored as JSON.</summary>
    public string? DataJson { get; private set; }

    public CampaignAudienceEnum Audience { get; private set; }

    /// <summary>
    /// Ids of the selected users, staff or facilities for the targeted
    /// audiences; null for the segment audiences. Stored as JSON.
    /// </summary>
    public string? TargetIdsJson { get; private set; }

    public DateTimeOffset? ScheduledAtUtc { get; private set; }
    public CampaignStatusEnum Status { get; private set; }

    public int RecipientCount { get; private set; }
    public int SentCount { get; private set; }
    public int FailedCount { get; private set; }
    public DateTimeOffset? SentAtUtc { get; private set; }
    public string? Error { get; private set; }

    /// <summary>Postgres xmin: a stale job instance cannot claim a campaign twice.</summary>
    public uint Version { get; private set; }

    private NotificationCampaign() { }

    public static NotificationCampaign Create(
        string title,
        string body,
        string? dataJson,
        CampaignAudienceEnum audience,
        string? targetIdsJson,
        DateTimeOffset? scheduledAtUtc,
        DateTimeOffset nowUtc,
        Guid createdByUserId)
    {
        var campaign = new NotificationCampaign
        {
            Title = title.Trim(),
            Body = body.Trim(),
            DataJson = string.IsNullOrWhiteSpace(dataJson) ? null : dataJson,
            Audience = audience,
            TargetIdsJson = string.IsNullOrWhiteSpace(targetIdsJson) ? null : targetIdsJson,
            ScheduledAtUtc = scheduledAtUtc,
            Status = scheduledAtUtc is null ? CampaignStatusEnum.Draft : CampaignStatusEnum.Scheduled,
            CreatedAtUtc = nowUtc,
            CreatedBy = createdByUserId
        };
        return campaign;
    }

    /// <summary>Puts a draft or scheduled campaign back in the immediate queue.</summary>
    public void QueueNow(DateTimeOffset nowUtc)
    {
        if (Status is CampaignStatusEnum.Sending or CampaignStatusEnum.Sent)
            return;

        ScheduledAtUtc = null;
        Status = CampaignStatusEnum.Draft;
        Error = null;
        UpdatedAtUtc = nowUtc;
    }

    public void Cancel(DateTimeOffset nowUtc)
    {
        if (Status is CampaignStatusEnum.Sent or CampaignStatusEnum.Cancelled)
            return;

        Status = CampaignStatusEnum.Cancelled;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkSending(int recipientCount, DateTimeOffset nowUtc)
    {
        Status = CampaignStatusEnum.Sending;
        RecipientCount = recipientCount;
        SentCount = 0;
        FailedCount = 0;
        SentAtUtc = null;
        Error = null;
        UpdatedAtUtc = nowUtc;
    }

    public void RecordProgress(int sent, int failed, DateTimeOffset nowUtc)
    {
        SentCount += sent;
        FailedCount += failed;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkSent(DateTimeOffset nowUtc)
    {
        Status = CampaignStatusEnum.Sent;
        SentAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkFailed(string error, DateTimeOffset nowUtc)
    {
        Status = CampaignStatusEnum.Failed;
        Error = error.Length > 500 ? error[..500] : error;
        SentAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}

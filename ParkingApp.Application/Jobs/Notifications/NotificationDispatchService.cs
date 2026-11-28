using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Jobs.Notifications;

/// <summary>
/// Delivers queued notifications through the push sender.
/// <para>
/// Rows are claimed before they are sent: a batch is stamped with this run's
/// claim id in one UPDATE that only matches still-pending rows, so if two job
/// instances run at once each row is sent by exactly one of them. A run that
/// dies mid-batch leaves its rows "Sending"; they are put back in the queue
/// once <see cref="StaleClaimAfter"/> has passed.
/// </para>
/// </summary>
public sealed class NotificationDispatchService(
    IApplicationDbContext context,
    IPushSender pushSender,
    ILogger<NotificationDispatchService> logger)
{
    public const int BatchSize = 100;
    public static readonly TimeSpan StaleClaimAfter = TimeSpan.FromMinutes(5);

    /// <summary>Sends one batch. Returns how many notifications it handled, so the caller can loop while there is a backlog.</summary>
    public async Task<int> DispatchBatchAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        // Release claims left behind by a run that crashed.
        var staleBefore = now - StaleClaimAfter;
        await context.Notifications
            .Where(n => n.PushStatus == PushStatusEnum.Sending && n.PushAttemptedAtUtc < staleBefore)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.PushStatus, PushStatusEnum.Pending)
                .SetProperty(n => n.PushClaimId, (Guid?)null), cancellationToken);

        var candidateIds = await context.Notifications.AsNoTracking()
            .Where(n => n.PushStatus == PushStatusEnum.Pending)
            .OrderBy(n => n.CreatedAtUtc)
            .Select(n => n.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (candidateIds.Count == 0)
            return 0;

        var claimId = Guid.NewGuid();
        await context.Notifications
            .Where(n => candidateIds.Contains(n.Id) && n.PushStatus == PushStatusEnum.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.PushStatus, PushStatusEnum.Sending)
                .SetProperty(n => n.PushClaimId, claimId)
                .SetProperty(n => n.PushAttemptedAtUtc, now), cancellationToken);

        var claimed = await context.Notifications
            .Where(n => n.PushClaimId == claimId)
            .ToListAsync(cancellationToken);

        if (claimed.Count == 0)
            return 0;

        var userIds = claimed.Where(n => n.UserId != null).Select(n => n.UserId!.Value).Distinct().ToList();
        var staffIds = claimed.Where(n => n.StaffId != null).Select(n => n.StaffId!.Value).Distinct().ToList();

        var devices = await context.PushDevices.AsNoTracking()
            .Where(d => (d.UserId != null && userIds.Contains(d.UserId.Value))
                        || (d.StaffId != null && staffIds.Contains(d.StaffId.Value)))
            .Select(d => new { d.UserId, d.StaffId, d.Token })
            .ToListAsync(cancellationToken);

        var tokensByUser = devices.Where(d => d.UserId != null).ToLookup(d => d.UserId!.Value, d => d.Token);
        var tokensByStaff = devices.Where(d => d.StaffId != null).ToLookup(d => d.StaffId!.Value, d => d.Token);
        var invalidTokens = new HashSet<string>();

        foreach (var notification in claimed)
        {
            var tokens = (notification.UserId is { } userId ? tokensByUser[userId] : tokensByStaff[notification.StaffId!.Value])
                .Where(t => !invalidTokens.Contains(t))
                .ToList();

            var sentAt = DateTimeOffset.UtcNow;

            if (tokens.Count == 0)
            {
                notification.MarkNoDevices(sentAt);
                continue;
            }

            try
            {
                var result = await pushSender.SendAsync(tokens, ToPush(notification), cancellationToken);
                invalidTokens.UnionWith(result.InvalidTokens);

                if (result.SuccessCount > 0)
                    notification.MarkPushSent(sentAt);
                else if (result.Error is null)
                    notification.MarkNoDevices(sentAt); // every token was dead
                else
                    notification.MarkPushFailed(result.Error, sentAt);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Push for notification {NotificationId} failed.", notification.Id);
                notification.MarkPushFailed(ex.Message, sentAt);
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        if (invalidTokens.Count > 0)
        {
            var dead = invalidTokens.ToList();
            await context.PushDevices.Where(d => dead.Contains(d.Token)).ExecuteDeleteAsync(cancellationToken);
            logger.LogInformation("Removed {Count} push token(s) FCM reported as invalid.", dead.Count);
        }

        return claimed.Count;
    }

    private static PushMessage ToPush(Domain.Notification notification)
    {
        var data = string.IsNullOrEmpty(notification.DataJson)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(notification.DataJson) ?? new Dictionary<string, string>();

        // Lets the app mark the inbox entry read when the push is tapped.
        data["notificationId"] = notification.Id.ToString();
        data.TryAdd("type", ((int)notification.Type).ToString());

        return new PushMessage(notification.Title, notification.Body, data);
    }
}

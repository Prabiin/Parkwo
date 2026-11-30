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
    // Matches the FCM multicast limit, so a campaign group needs at most one
    // send call when every recipient has one device.
    public const int BatchSize = 500;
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

        IReadOnlyList<string> TokensFor(Domain.Notification notification)
            => (notification.UserId is { } userId ? tokensByUser[userId] : tokensByStaff[notification.StaffId!.Value])
                .Where(t => !invalidTokens.Contains(t))
                .Distinct()
                .ToList();

        // Campaign rows are pushed together: one multicast request carries the
        // same message to every device in the group, then each inbox row is
        // marked from its own device's result.
        foreach (var group in claimed.Where(n => n.CampaignId != null).GroupBy(n => n.CampaignId!.Value))
        {
            await DispatchCampaignGroupAsync(group.ToList(), TokensFor, invalidTokens, cancellationToken);
        }

        foreach (var notification in claimed.Where(n => n.CampaignId == null))
        {
            var tokens = TokensFor(notification);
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

    private async Task DispatchCampaignGroupAsync(
        IReadOnlyList<Domain.Notification> group,
        Func<Domain.Notification, IReadOnlyList<string>> tokensFor,
        HashSet<string> invalidTokens,
        CancellationToken cancellationToken)
    {
        var sentAt = DateTimeOffset.UtcNow;

        // No notificationId: the same payload goes to every recipient, and the
        // app routes on campaignId/type instead of one recipient's inbox row.
        var message = ToPush(group[0], includeNotificationId: false);
        var tokenResults = new Dictionary<string, bool>();
        var errors = new List<string>();
        var tokens = group.SelectMany(tokensFor).Distinct().ToList();
        var calls = 0;

        foreach (var chunk in tokens.Chunk(BatchSize))
        {
            calls++;
            try
            {
                var result = await pushSender.SendAsync(chunk, message, cancellationToken);
                invalidTokens.UnionWith(result.InvalidTokens);

                if (result.TokenResults is not null)
                {
                    foreach (var (token, succeeded) in result.TokenResults)
                        tokenResults[token] = succeeded;
                }
                else if (result.SuccessCount > 0)
                {
                    // Senders that do not report per-token outcomes: be
                    // optimistic, but only for tokens in this call.
                    foreach (var token in chunk)
                        tokenResults[token] = true;
                }

                if (result.Error is not null)
                    errors.Add(result.Error);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Grouped push for campaign {CampaignId} failed.", group[0].CampaignId);
                errors.Add(ex.Message);
                foreach (var token in chunk)
                    tokenResults[token] = false;
            }
        }

        var error = errors.Count > 0 ? string.Join("; ", errors.Distinct()) : null;

        foreach (var notification in group)
        {
            var notificationTokens = tokensFor(notification);
            if (notificationTokens.Count == 0)
                notification.MarkNoDevices(sentAt);
            else if (notificationTokens.Any(t => tokenResults.TryGetValue(t, out var succeeded) && succeeded))
                notification.MarkPushSent(sentAt);
            else if (error is not null)
                notification.MarkPushFailed(error, sentAt);
            else
                notification.MarkNoDevices(sentAt); // every device was dead
        }

        logger.LogInformation(
            "Campaign {CampaignId}: grouped {Count} notification(s) into {Calls} multicast call(s).",
            group[0].CampaignId, group.Count, calls);
    }

    private static PushMessage ToPush(Domain.Notification notification, bool includeNotificationId = true)
    {
        var data = string.IsNullOrEmpty(notification.DataJson)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(notification.DataJson) ?? new Dictionary<string, string>();

        if (includeNotificationId)
        {
            // Lets the app mark the inbox entry read when the push is tapped.
            data["notificationId"] = notification.Id.ToString();
        }

        data.TryAdd("type", ((int)notification.Type).ToString());

        return new PushMessage(notification.Title, notification.Body, data);
    }
}

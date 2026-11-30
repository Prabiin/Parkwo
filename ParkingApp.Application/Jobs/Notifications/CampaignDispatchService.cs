using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Jobs.Notifications;

public sealed class CampaignDispatchOptions
{
    public const string SectionName = "Jobs:CampaignDispatch";

    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 30;

    /// <summary>A sending campaign with no progress for this long is put back
    /// in the queue after a crashed run. Recipients already fanned out are
    /// skipped on the retry, so this cannot duplicate inbox rows.</summary>
    public int StaleAfterMinutes { get; set; } = 10;
}

/// <summary>
/// Turns due BackOffice campaigns into one notification row per recipient.
/// Rows stay in the normal outbox; the notification dispatcher multicasts the
/// campaign rows together. A row-version token on the campaign means two job
/// instances cannot claim the same campaign.
/// </summary>
public sealed class CampaignDispatchService(
    IApplicationDbContext context,
    INotificationWriter notifications,
    CampaignDispatchOptions options,
    ILogger<CampaignDispatchService> logger)
{
    private const int CampaignBatchSize = 10;
    private const int FanOutChunkSize = 500;

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var staleBefore = now.AddMinutes(-Math.Max(1, options.StaleAfterMinutes));

        await context.NotificationCampaigns
            .Where(c => c.Status == CampaignStatusEnum.Sending && c.UpdatedAtUtc < staleBefore)
            .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.Status, CampaignStatusEnum.Draft)
                    .SetProperty(c => c.UpdatedAtUtc, (DateTimeOffset?)now),
                cancellationToken);

        var due = await context.NotificationCampaigns
            .Where(c => c.Status == CampaignStatusEnum.Draft
                        || (c.Status == CampaignStatusEnum.Scheduled && c.ScheduledAtUtc <= now))
            .OrderBy(c => c.ScheduledAtUtc ?? c.CreatedAtUtc)
            .Take(CampaignBatchSize)
            .ToListAsync(cancellationToken);

        var handled = 0;
        foreach (var campaign in due)
        {
            try
            {
                var (userIds, staffIds) = await ResolveAudienceAsync(campaign, cancellationToken);

                // A stale run may have fanned out part of the campaign already.
                var existingUsers = await context.Notifications.AsNoTracking()
                    .Where(n => n.CampaignId == campaign.Id && n.UserId != null && userIds.Contains(n.UserId.Value))
                    .Select(n => n.UserId!.Value)
                    .ToListAsync(cancellationToken);
                var existingStaff = await context.Notifications.AsNoTracking()
                    .Where(n => n.CampaignId == campaign.Id && n.StaffId != null && staffIds.Contains(n.StaffId.Value))
                    .Select(n => n.StaffId!.Value)
                    .ToListAsync(cancellationToken);

                userIds = userIds.Except(existingUsers).ToList();
                staffIds = staffIds.Except(existingStaff).ToList();

                campaign.MarkSending(userIds.Count + staffIds.Count, now);
                await context.SaveChangesAsync(cancellationToken);

                var message = NotificationMessages.Promotion(campaign.Title, campaign.Body, campaign.DataJson, campaign.Id);

                foreach (var chunk in userIds.Chunk(FanOutChunkSize))
                {
                    notifications.ToUsers(chunk, message, campaign.Id);
                    await context.SaveChangesAsync(cancellationToken);
                }

                foreach (var chunk in staffIds.Chunk(FanOutChunkSize))
                {
                    notifications.ToStaff(chunk, message, campaign.Id);
                    await context.SaveChangesAsync(cancellationToken);
                }

                campaign.MarkSent(DateTimeOffset.UtcNow);
                await context.SaveChangesAsync(cancellationToken);
                handled++;

                logger.LogInformation(
                    "Campaign {CampaignId} fanned out to {Users} user(s) and {Staff} staff member(s).",
                    campaign.Id, userIds.Count, staffIds.Count);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another job instance claimed it between the query and the save.
                context.Detach(campaign);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Campaign {CampaignId} fan-out failed.", campaign.Id);
                context.Detach(campaign);

                var failed = await context.NotificationCampaigns.FindAsync([campaign.Id], cancellationToken);
                if (failed is not null)
                {
                    failed.MarkFailed(ex.Message, DateTimeOffset.UtcNow);
                    await context.SaveChangesAsync(cancellationToken);
                }
            }
        }

        return handled;
    }

    private async Task<(List<Guid> Users, List<Guid> Staff)> ResolveAudienceAsync(
        Domain.NotificationCampaign campaign,
        CancellationToken cancellationToken)
    {
        switch (campaign.Audience)
        {
            case CampaignAudienceEnum.AllUsers:
            {
                var users = await context.Users.Select(u => u.Id).ToListAsync(cancellationToken);
                return (users, new List<Guid>());
            }

            case CampaignAudienceEnum.Providers:
            {
                var individuals = await context.ParkingProviders
                    .Where(p => p.OwnerUserId != null)
                    .Select(p => p.OwnerUserId!.Value)
                    .ToListAsync(cancellationToken);
                var organizations = await context.ParkingProviders
                    .Where(p => p.OwnerOrganization != null)
                    .Select(p => p.OwnerOrganization!.OwnerUserId)
                    .ToListAsync(cancellationToken);
                return (individuals.Concat(organizations).Distinct().ToList(), new List<Guid>());
            }

            case CampaignAudienceEnum.GateStaff:
            {
                var staff = await context.Staffs
                    .Where(s => s.IsActive && !s.IsDeleted)
                    .Select(s => s.Id)
                    .ToListAsync(cancellationToken);
                return (new List<Guid>(), staff);
            }

            case CampaignAudienceEnum.FacilityStaff:
            {
                var facilityIds = ParseTargets(campaign.TargetIdsJson);
                var staff = await context.Staffs
                    .Where(s => s.IsActive && !s.IsDeleted && facilityIds.Contains(s.FacilityId))
                    .Select(s => s.Id)
                    .ToListAsync(cancellationToken);
                return (new List<Guid>(), staff);
            }

            case CampaignAudienceEnum.SelectedUsers:
            {
                var ids = ParseTargets(campaign.TargetIdsJson);
                var users = await context.Users.Where(u => ids.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
                return (users, new List<Guid>());
            }

            case CampaignAudienceEnum.SelectedStaff:
            {
                var ids = ParseTargets(campaign.TargetIdsJson);
                var staff = await context.Staffs
                    .Where(s => s.IsActive && !s.IsDeleted && ids.Contains(s.Id))
                    .Select(s => s.Id)
                    .ToListAsync(cancellationToken);
                return (new List<Guid>(), staff);
            }

            default:
                return (new List<Guid>(), new List<Guid>());
        }
    }

    private static List<Guid> ParseTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

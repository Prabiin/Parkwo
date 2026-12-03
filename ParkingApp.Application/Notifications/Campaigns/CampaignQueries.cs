using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Notifications.Campaigns;

public sealed record CampaignResponse(
    Guid Id,
    string Title,
    string Body,
    string? DataJson,
    CampaignAudienceEnum Audience,
    string? TargetIdsJson,
    DateTimeOffset? ScheduledAtUtc,
    CampaignStatusEnum Status,
    int RecipientCount,
    int SentCount,
    int FailedCount,
    DateTimeOffset? SentAtUtc,
    string? Error,
    DateTimeOffset CreatedAtUtc,
    // Recipients with no registered phone (never logged in on the app, or
    // their token was dropped as invalid).
    int NoDeviceCount = 0,
    // Still queued for the push job.
    int PendingCount = 0,
    // First push error Firebase returned for this campaign, if any.
    string? PushError = null);

public sealed record CampaignListResponse(
    IReadOnlyList<CampaignResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>BackOffice campaign list, newest first; optional status filter.</summary>
public sealed record GetNotificationCampaignsQuery(CampaignStatusEnum? Status, int Page = 1, int PageSize = 20)
    : IRequestResult<GetNotificationCampaignsQuery, CampaignListResponse>;

public sealed class GetNotificationCampaignsQueryValidator : AbstractValidator<GetNotificationCampaignsQuery>
{
    public GetNotificationCampaignsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetNotificationCampaignsQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetNotificationCampaignsQuery, CampaignListResponse>
{
    public async Task<Result<CampaignListResponse>> Handle(
        GetNotificationCampaignsQuery request,
        CancellationToken cancellationToken = default)
    {
        var query = context.NotificationCampaigns.AsNoTracking();
        if (request.Status is { } status)
            query = query.Where(c => c.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(CampaignProjection.Project(context.Notifications))
            .ToListAsync(cancellationToken);

        return Result<CampaignListResponse>.Success(new CampaignListResponse(items, request.Page, request.PageSize, totalCount));
    }
}

public sealed record GetNotificationCampaignByIdQuery(Guid CampaignId)
    : IRequestResult<GetNotificationCampaignByIdQuery, CampaignResponse>;

public sealed class GetNotificationCampaignByIdQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetNotificationCampaignByIdQuery, CampaignResponse>
{
    public async Task<Result<CampaignResponse>> Handle(
        GetNotificationCampaignByIdQuery request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await context.NotificationCampaigns.AsNoTracking()
            .Where(c => c.Id == request.CampaignId)
            .Select(CampaignProjection.Project(context.Notifications))
            .FirstOrDefaultAsync(cancellationToken);

        return campaign is null
            ? Result<CampaignResponse>.Failure("Notification campaign not found.", 404)
            : Result<CampaignResponse>.Success(campaign);
    }
}

public sealed record AudienceUserOption(Guid Id, string Name, string PhoneNumber, bool IsProvider);

public sealed record AudienceStaffOption(Guid Id, string FullName, Guid FacilityId, string? FacilityName);

public sealed record CampaignAudienceOptionsResponse(
    IReadOnlyList<AudienceUserOption> Users,
    IReadOnlyList<AudienceStaffOption> Staff);

/// <summary>
/// Searchable picker for campaigns addressed to selected users or staff.
/// Owner-only resolution is unchanged: an organization's members are not
/// offered as owners here.
/// </summary>
public sealed record GetCampaignAudienceOptionsQuery(string? Search, int PageSize = 50)
    : IRequestResult<GetCampaignAudienceOptionsQuery, CampaignAudienceOptionsResponse>;

public sealed class GetCampaignAudienceOptionsQueryValidator : AbstractValidator<GetCampaignAudienceOptionsQuery>
{
    public GetCampaignAudienceOptionsQueryValidator()
        => RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
}

public sealed class GetCampaignAudienceOptionsQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetCampaignAudienceOptionsQuery, CampaignAudienceOptionsResponse>
{
    public async Task<Result<CampaignAudienceOptionsResponse>> Handle(
        GetCampaignAudienceOptionsQuery request,
        CancellationToken cancellationToken = default)
    {
        var term = request.Search?.Trim();
        var limit = Math.Clamp(request.PageSize, 1, 50);

        var individualOwners = await context.ParkingProviders
            .Where(p => p.OwnerUserId != null)
            .Select(p => p.OwnerUserId!.Value)
            .ToListAsync(cancellationToken);
        var organizationOwners = await context.ParkingProviders
            .Where(p => p.OwnerOrganization != null)
            .Select(p => p.OwnerOrganization!.OwnerUserId)
            .ToListAsync(cancellationToken);
        var providerOwnerIds = individualOwners.Concat(organizationOwners).ToHashSet();

        var users = await context.Users.AsNoTracking()
            .Where(u => term == null || u.PhoneNumber.Contains(term) || (u.FullName != null && u.FullName.Contains(term)))
            .OrderBy(u => u.FullName)
            .Take(limit)
            .Select(u => new AudienceUserOption(u.Id, u.FullName ?? u.PhoneNumber, u.PhoneNumber, providerOwnerIds.Contains(u.Id)))
            .ToListAsync(cancellationToken);

        var staff = await context.Staffs.AsNoTracking()
            .Where(s => s.IsActive && !s.IsDeleted
                        && (term == null || s.PhoneNumber.Contains(term) || s.FullName.Contains(term)))
            .OrderBy(s => s.FullName)
            .Take(limit)
            .Select(s => new AudienceStaffOption(s.Id, s.FullName, s.FacilityId, s.Facility!.Name))
            .ToListAsync(cancellationToken);

        return Result<CampaignAudienceOptionsResponse>.Success(new CampaignAudienceOptionsResponse(users, staff));
    }
}

/// <summary>
/// Delivery counts come live from the campaign's inbox rows. "Sent" on the
/// campaign only means it was fanned out; whether a phone got it is decided
/// later by the notification dispatcher, row by row.
/// </summary>
internal static class CampaignProjection
{
    internal static System.Linq.Expressions.Expression<Func<Domain.NotificationCampaign, CampaignResponse>> Project(
        IQueryable<Domain.Notification> notifications)
        => c => new CampaignResponse(
            c.Id, c.Title, c.Body, c.DataJson, c.Audience, c.TargetIdsJson, c.ScheduledAtUtc,
            c.Status, c.RecipientCount,
            notifications.Count(n => n.CampaignId == c.Id && n.PushStatus == PushStatusEnum.Sent),
            notifications.Count(n => n.CampaignId == c.Id && n.PushStatus == PushStatusEnum.Failed),
            c.SentAtUtc, c.Error, c.CreatedAtUtc,
            notifications.Count(n => n.CampaignId == c.Id && n.PushStatus == PushStatusEnum.NoDevices),
            notifications.Count(n => n.CampaignId == c.Id
                                     && (n.PushStatus == PushStatusEnum.Pending || n.PushStatus == PushStatusEnum.Sending)),
            notifications.Where(n => n.CampaignId == c.Id && n.PushError != null)
                .Select(n => n.PushError).FirstOrDefault());
}

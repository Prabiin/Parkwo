using Microsoft.AspNetCore.Mvc;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Notifications.Campaigns;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis.BackOffice.Notifications;

/// <summary>
/// BackOffice broadcast management. Creating a campaign only writes a row;
/// the campaign job resolves its audience and the push job multicasts the
/// resulting notifications.
/// </summary>
public class BackOfficeNotificationsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("notifications/campaigns", List)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "List");
        group.MapGet("notifications/campaigns/audience-options", AudienceOptions)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "List");
        group.MapGet("notifications/campaigns/{id:guid}", Detail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "View");
        group.MapPost("notifications/campaigns", Create)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "Add");
        group.MapPost("notifications/campaigns/{id:guid}/send", SendNow)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "Edit");
        group.MapPost("notifications/campaigns/{id:guid}/cancel", Cancel)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Notifications", "Edit");
    }

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        CampaignStatusEnum? status, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
        => await ExecuteQuery<GetNotificationCampaignsQuery, CampaignListResponse>(sender,
            new GetNotificationCampaignsQuery(status, page, pageSize), serviceProvider, cancellationToken);

    private static async Task<IResult> AudienceOptions(ISender sender, IServiceProvider serviceProvider,
        string? search, int pageSize = 50, CancellationToken cancellationToken = default)
        => await ExecuteQuery<GetCampaignAudienceOptionsQuery, CampaignAudienceOptionsResponse>(sender,
            new GetCampaignAudienceOptionsQuery(search, pageSize), serviceProvider, cancellationToken);

    private static async Task<IResult> Detail(ISender sender, IServiceProvider serviceProvider,
        Guid id, CancellationToken cancellationToken)
        => await ExecuteQuery<GetNotificationCampaignByIdQuery, CampaignResponse>(sender,
            new GetNotificationCampaignByIdQuery(id), serviceProvider, cancellationToken);

    private static async Task<IResult> Create([FromBody] CampaignRequest request,
        ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => await ExecuteCommand<CreateNotificationCampaignCommand, Guid>(sender,
            new CreateNotificationCampaignCommand(
                request.Title ?? string.Empty,
                request.Body ?? string.Empty,
                request.DataJson,
                request.Audience,
                request.TargetIds,
                request.ScheduledAtUtc),
            serviceProvider, cancellationToken);

    private static async Task<IResult> SendNow(Guid id, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteCommand<SendNotificationCampaignNowCommand, Unit>(sender,
            new SendNotificationCampaignNowCommand(id), serviceProvider, cancellationToken);

    private static async Task<IResult> Cancel(Guid id, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteCommand<CancelNotificationCampaignCommand, Unit>(sender,
            new CancelNotificationCampaignCommand(id), serviceProvider, cancellationToken);
}

public sealed class CampaignRequest
{
    public string? Title { get; set; }

    public string? Body { get; set; }

    public string? DataJson { get; set; }

    public CampaignAudienceEnum Audience { get; set; }

    public List<Guid>? TargetIds { get; set; }

    public DateTimeOffset? ScheduledAtUtc { get; set; }
}

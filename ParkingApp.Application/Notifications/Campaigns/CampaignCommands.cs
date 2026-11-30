using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Notifications.Campaigns;

/// <summary>
/// Saves a broadcast for later or immediate delivery. No push happens here:
/// the campaign job resolves the audience, fans it out to inbox/outbox rows and
/// the notification dispatcher sends those in grouped multicast batches.
/// </summary>
public sealed record CreateNotificationCampaignCommand(
    string Title,
    string Body,
    string? DataJson,
    CampaignAudienceEnum Audience,
    IReadOnlyList<Guid>? TargetIds,
    DateTimeOffset? ScheduledAtUtc)
    : IRequestResult<CreateNotificationCampaignCommand, Guid>;

public sealed class CreateNotificationCampaignCommandValidator : AbstractValidator<CreateNotificationCampaignCommand>
{
    public CreateNotificationCampaignCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(NotificationCampaign.MaxTitleLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(NotificationCampaign.MaxBodyLength);
        RuleFor(x => x.Audience).IsInEnum();
        RuleFor(x => x.DataJson).Must(BeValidDataJson)
            .WithMessage("Data must be a JSON object of string values.");
        RuleFor(x => x.TargetIds).Must((command, _) => HaveTargets(command))
            .WithMessage("Target ids are required for a targeted audience.");
        RuleFor(x => x.ScheduledAtUtc).Must(time => time is null || time > DateTimeOffset.UtcNow)
            .WithMessage("ScheduledAtUtc must be in the future.");
    }

    private static bool BeValidDataJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return true;

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HaveTargets(CreateNotificationCampaignCommand command)
        => command.Audience switch
        {
            CampaignAudienceEnum.FacilityStaff or CampaignAudienceEnum.SelectedUsers or CampaignAudienceEnum.SelectedStaff
                => command.TargetIds is { Count: > 0 },
            _ => true
        };
}

public sealed class CreateNotificationCampaignCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<CreateNotificationCampaignCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        CreateNotificationCampaignCommand request,
        CancellationToken cancellationToken = default)
    {
        var operatorId = currentUser.UserId;
        if (operatorId is null)
            return Result<Guid>.Failure("Authentication required.", 401);

        var targetIds = request.TargetIds is { Count: > 0 }
            ? JsonSerializer.Serialize(request.TargetIds.Distinct().ToList())
            : null;

        var campaign = NotificationCampaign.Create(
            request.Title,
            request.Body,
            request.DataJson,
            request.Audience,
            targetIds,
            request.ScheduledAtUtc,
            DateTimeOffset.UtcNow,
            operatorId.Value);

        context.NotificationCampaigns.Add(campaign);
        await auditWriter.RecordAsync(
            "Create", "NotificationCampaign", campaign.Id,
            $"Created {(request.ScheduledAtUtc is null ? "immediate" : "scheduled")} campaign '{campaign.Title}' for {request.Audience}.",
            cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(campaign.Id);
    }
}

/// <summary>Cancels a campaign that has not already been sent.</summary>
public sealed record CancelNotificationCampaignCommand(Guid CampaignId)
    : IRequestResult<CancelNotificationCampaignCommand, Unit>;

public sealed class CancelNotificationCampaignCommandHandler(
    IApplicationDbContext context,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<CancelNotificationCampaignCommand, Unit>
{
    public async Task<Result<Unit>> Handle(
        CancelNotificationCampaignCommand request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await context.NotificationCampaigns
            .FirstOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken);

        if (campaign is null)
            return Result<Unit>.Failure("Notification campaign not found.", 404);

        if (campaign.Status is CampaignStatusEnum.Sent or CampaignStatusEnum.Cancelled)
            return Result<Unit>.Failure("A sent or cancelled campaign cannot be cancelled.", 409);

        campaign.Cancel(DateTimeOffset.UtcNow);
        await auditWriter.RecordAsync(
            "Cancel", "NotificationCampaign", campaign.Id, $"Cancelled campaign '{campaign.Title}'.", cancellationToken);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<Unit>.Failure("This campaign was just changed. Refresh and try again.", 409);
        }

        return Result<Unit>.Success(Unit.Value);
    }
}

/// <summary>Puts a scheduled (or failed) campaign back in the immediate queue.</summary>
public sealed record SendNotificationCampaignNowCommand(Guid CampaignId)
    : IRequestResult<SendNotificationCampaignNowCommand, Unit>;

public sealed class SendNotificationCampaignNowCommandHandler(
    IApplicationDbContext context,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<SendNotificationCampaignNowCommand, Unit>
{
    public async Task<Result<Unit>> Handle(
        SendNotificationCampaignNowCommand request,
        CancellationToken cancellationToken = default)
    {
        var campaign = await context.NotificationCampaigns
            .FirstOrDefaultAsync(c => c.Id == request.CampaignId, cancellationToken);

        if (campaign is null)
            return Result<Unit>.Failure("Notification campaign not found.", 404);

        if (campaign.Status is CampaignStatusEnum.Sending or CampaignStatusEnum.Sent)
            return Result<Unit>.Failure("This campaign is already in the delivery pipeline.", 409);

        campaign.QueueNow(DateTimeOffset.UtcNow);
        await auditWriter.RecordAsync(
            "Send", "NotificationCampaign", campaign.Id, $"Queued campaign '{campaign.Title}' for immediate delivery.", cancellationToken);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result<Unit>.Failure("This campaign was just changed. Refresh and try again.", 409);
        }

        return Result<Unit>.Success(Unit.Value);
    }
}

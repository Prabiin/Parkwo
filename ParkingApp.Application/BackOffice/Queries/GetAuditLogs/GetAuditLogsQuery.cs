using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.BackOffice.Queries.GetAuditLogs;

public sealed record AuditLogResponse(
    Guid AuditLogId,
    DateTimeOffset OccurredAtUtc,
    Guid? ActorUserId,
    string? ActorUserName,
    string? IpAddress,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? Details);

public sealed record GetAuditLogsResponse(
    IReadOnlyList<AuditLogResponse> AuditLogs,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>
/// The BackOffice audit trail, newest first. Every filter is optional and they
/// combine: "what did this operator do last week", "everything that happened
/// to this role", "every Delete". <see cref="Search"/> matches the actor's
/// username or the free-text details.
/// </summary>
public sealed record GetAuditLogsQuery(
    Guid? ActorUserId,
    string? Action,
    string? EntityType,
    Guid? EntityId,
    string? Search,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    int Page = 1,
    int PageSize = 20)
    : IRequestResult<GetAuditLogsQuery, GetAuditLogsResponse>;

public sealed class GetAuditLogsQueryValidator : AbstractValidator<GetAuditLogsQuery>
{
    public GetAuditLogsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.ToUtc)
            .GreaterThanOrEqualTo(x => x.FromUtc)
            .When(x => x.FromUtc.HasValue && x.ToUtc.HasValue);
    }
}

public sealed class GetAuditLogsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetAuditLogsQuery, GetAuditLogsResponse>
{
    public async Task<Result<GetAuditLogsResponse>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetAuditLogsResponse>();
        var providerId = scope.Value!.ProviderId;

        // A client sees only what their own provider's back-office users did.
        var query = context.BackOfficeAuditLogs.AsNoTracking()
            .Where(a => providerId == null
                        || context.BackOfficeUsers.Any(u => u.Id == a.ActorUserId && u.CustomerProviderId == providerId));

        if (request.ActorUserId is { } actorId)
            query = query.Where(a => a.ActorUserId == actorId);
        if (!string.IsNullOrWhiteSpace(request.Action))
            query = query.Where(a => a.Action == request.Action);
        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(a => a.EntityType == request.EntityType);
        if (request.EntityId is { } entityId)
            query = query.Where(a => a.EntityId == entityId);
        if (request.FromUtc is { } from)
            query = query.Where(a => a.OccurredAtUtc >= from);
        if (request.ToUtc is { } to)
            query = query.Where(a => a.OccurredAtUtc <= to);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(a => (a.ActorUserName != null && a.ActorUserName.ToLower().Contains(term))
                                     || (a.Details != null && a.Details.ToLower().Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.OccurredAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(a => new AuditLogResponse(
                a.Id, a.OccurredAtUtc, a.ActorUserId, a.ActorUserName, a.IpAddress,
                a.Action, a.EntityType, a.EntityId, a.Details))
            .ToListAsync(cancellationToken);

        return Result<GetAuditLogsResponse>.Success(new GetAuditLogsResponse(
            items, request.Page, request.PageSize, totalCount));
    }
}

/// <summary>One audit entry.</summary>
public sealed record GetAuditLogByIdQuery(Guid AuditLogId)
    : IRequestResult<GetAuditLogByIdQuery, AuditLogResponse>;

public sealed class GetAuditLogByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetAuditLogByIdQuery, AuditLogResponse>
{
    public async Task<Result<AuditLogResponse>> Handle(GetAuditLogByIdQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<AuditLogResponse>();
        var providerId = scope.Value!.ProviderId;

        var entry = await context.BackOfficeAuditLogs.AsNoTracking()
            .Where(a => providerId == null
                        || context.BackOfficeUsers.Any(u => u.Id == a.ActorUserId && u.CustomerProviderId == providerId))
            .Where(a => a.Id == request.AuditLogId)
            .Select(a => new AuditLogResponse(
                a.Id, a.OccurredAtUtc, a.ActorUserId, a.ActorUserName, a.IpAddress,
                a.Action, a.EntityType, a.EntityId, a.Details))
            .FirstOrDefaultAsync(cancellationToken);

        return entry is null
            ? Result<AuditLogResponse>.Failure("Audit log entry not found.", 404)
            : Result<AuditLogResponse>.Success(entry);
    }
}

public sealed record AuditLogActorOption(Guid ActorUserId, string? ActorUserName);

public sealed record GetAuditLogInitResponse(
    IReadOnlyList<string> Actions,
    IReadOnlyList<string> EntityTypes,
    IReadOnlyList<AuditLogActorOption> Actors);

/// <summary>
/// Filter options for the audit log page: the actions, entity types and
/// actors that actually occur in the trail, so the dropdowns never offer a
/// value that matches nothing.
/// </summary>
public sealed record GetAuditLogInitQuery
    : IRequestResult<GetAuditLogInitQuery, GetAuditLogInitResponse>;

public sealed class GetAuditLogInitQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetAuditLogInitQuery, GetAuditLogInitResponse>
{
    public async Task<Result<GetAuditLogInitResponse>> Handle(GetAuditLogInitQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetAuditLogInitResponse>();
        var providerId = scope.Value!.ProviderId;

        var logs = context.BackOfficeAuditLogs.AsNoTracking()
            .Where(a => providerId == null
                        || context.BackOfficeUsers.Any(u => u.Id == a.ActorUserId && u.CustomerProviderId == providerId));

        var actions = await logs.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(cancellationToken);
        var entityTypes = await logs.Select(a => a.EntityType).Distinct().OrderBy(e => e).ToListAsync(cancellationToken);

        // An actor may have been renamed over time; show the latest name used.
        var actors = await logs
            .Where(a => a.ActorUserId != null)
            .GroupBy(a => a.ActorUserId!.Value)
            .Select(g => new AuditLogActorOption(
                g.Key,
                g.OrderByDescending(a => a.OccurredAtUtc).Select(a => a.ActorUserName).FirstOrDefault()))
            .ToListAsync(cancellationToken);

        return Result<GetAuditLogInitResponse>.Success(new GetAuditLogInitResponse(
            actions, entityTypes, actors.OrderBy(a => a.ActorUserName).ToList()));
    }
}

using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.BackOffice.Queries.GetAuditLogs;
using ParkingApp.Application.Common.Cqrs;

namespace ParkingApp.Api.Apis.BackOffice.AuditLogs;

/// <summary>
/// Read-only view of the BackOffice audit trail. The trail is append-only,
/// so there is deliberately no write endpoint here.
/// </summary>
public class BackOfficeAuditLogsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("audit-logs/init", Init)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("AuditLog", "List");
        group.MapGet("audit-logs", List)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("AuditLog", "List");
        group.MapGet("audit-logs/{auditLogId:guid}", Detail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("AuditLog", "View");
    }

    private static async Task<IResult> Init(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetAuditLogInitQuery, GetAuditLogInitResponse>(sender,
            new GetAuditLogInitQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        Guid? actorUserId, string? action, string? entityType, Guid? entityId, string? search,
        DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? page, int? pageSize,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetAuditLogsQuery, GetAuditLogsResponse>(sender,
            new GetAuditLogsQuery(actorUserId, action, entityType, entityId, search, fromUtc, toUtc,
                page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static async Task<IResult> Detail(ISender sender, IServiceProvider serviceProvider,
        Guid auditLogId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetAuditLogByIdQuery, AuditLogResponse>(sender,
            new GetAuditLogByIdQuery(auditLogId), serviceProvider, cancellationToken);
}

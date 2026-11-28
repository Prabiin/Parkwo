using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Notifications;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis;

/// <summary>
/// Push registration and the notification inbox, for the rider app (riders
/// and parking owners) under <c>/devices</c> and <c>/notifications</c>, and for
/// the staff app under <c>/staff/devices</c> and <c>/staff/notifications</c>.
/// Same handlers behind both: the token decides whose devices and inbox they
/// touch.
/// </summary>
public class NotificationApi : EndpointGroupBase
{
    public override void Map(IEndpointRouteBuilder app)
    {
        // Any signed-in rider, profile complete or not: pushes should work
        // from the first login.
        MapRoutes(app.MapGroup("").RequireAuthorization());
        MapRoutes(app.MapGroup("staff").RequireAuthorization(StaffApi.StaffPolicy));
    }

    private static void MapRoutes(RouteGroupBuilder group)
    {
        group.MapPost("devices", Register);
        // POST rather than DELETE: the token is long and goes in a body, not a URL.
        group.MapPost("devices/unregister", Unregister);

        group.MapGet("notifications", List);
        group.MapPut("notifications/{notificationId:guid}/read", MarkRead);
        group.MapPut("notifications/read-all", MarkAllRead);
    }

    private static async Task<IResult> Register(ISender sender, IServiceProvider serviceProvider,
        RegisterDeviceRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<RegisterPushDeviceCommand, Unit>(sender,
            new RegisterPushDeviceCommand(request.Token, request.Platform, request.DeviceName),
            serviceProvider, cancellationToken);

    private static async Task<IResult> Unregister(ISender sender, IServiceProvider serviceProvider,
        UnregisterDeviceRequest request, CancellationToken cancellationToken)
        => await ExecuteCommand<UnregisterPushDeviceCommand, Unit>(sender,
            new UnregisterPushDeviceCommand(request.Token), serviceProvider, cancellationToken);

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        bool? unreadOnly, int? page, int? pageSize, CancellationToken cancellationToken)
        => await ExecuteQuery<GetNotificationsQuery, GetNotificationsResponse>(sender,
            new GetNotificationsQuery(unreadOnly ?? false, page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static async Task<IResult> MarkRead(ISender sender, IServiceProvider serviceProvider,
        Guid notificationId, CancellationToken cancellationToken)
        => await ExecuteCommand<MarkNotificationReadCommand, Unit>(sender,
            new MarkNotificationReadCommand(notificationId), serviceProvider, cancellationToken);

    private static async Task<IResult> MarkAllRead(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteCommand<MarkAllNotificationsReadCommand, Unit>(sender,
            new MarkAllNotificationsReadCommand(), serviceProvider, cancellationToken);

    public sealed record RegisterDeviceRequest(string Token, DevicePlatformEnum Platform, string? DeviceName);

    public sealed record UnregisterDeviceRequest(string Token);
}

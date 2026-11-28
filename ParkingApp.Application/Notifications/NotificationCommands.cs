using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Notifications;

// Every command and query here serves both apps: the caller's token decides
// whether it acts on a rider/owner (UserId) or on a staff member (StaffId).

internal static class Recipient
{
    public static bool TryGet(ICurrentUserService currentUser, out Guid? userId, out Guid? staffId)
    {
        userId = currentUser.IsStaff ? null : currentUser.UserId;
        staffId = currentUser.IsStaff ? currentUser.StaffId : null;
        return userId is not null || staffId is not null;
    }

    public static IQueryable<Notification> Own(this IQueryable<Notification> query, Guid? userId, Guid? staffId)
        => userId is { } u ? query.Where(n => n.UserId == u) : query.Where(n => n.StaffId == staffId);
}

/// <summary>
/// Registers (or refreshes) this install's FCM token for the signed-in
/// account. Call it after login and whenever Firebase rotates the token. A
/// token already registered to another account moves to this one.
/// </summary>
public sealed record RegisterPushDeviceCommand(string Token, DevicePlatformEnum Platform, string? DeviceName)
    : IRequestResult<RegisterPushDeviceCommand, Unit>;

public sealed class RegisterPushDeviceCommandValidator : AbstractValidator<RegisterPushDeviceCommand>
{
    public RegisterPushDeviceCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Platform).IsInEnum();
        RuleFor(x => x.DeviceName).MaximumLength(200);
    }
}

public sealed class RegisterPushDeviceCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<RegisterPushDeviceCommand, Unit>
{
    public async Task<Result<Unit>> Handle(RegisterPushDeviceCommand request, CancellationToken cancellationToken = default)
    {
        if (!Recipient.TryGet(currentUser, out var userId, out var staffId))
            return Result<Unit>.Failure("Authentication required.", 401);

        var token = request.Token.Trim();
        var now = DateTimeOffset.UtcNow;

        var device = await context.PushDevices.FirstOrDefaultAsync(d => d.Token == token, cancellationToken);
        if (device is null)
        {
            device = new PushDevice { Token = token, CreatedAtUtc = now };
            context.PushDevices.Add(device);
        }

        device.AssignTo(userId, staffId, request.Platform, request.DeviceName, now);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

/// <summary>Stops pushes to this install. Call on logout, before the token is discarded.</summary>
public sealed record UnregisterPushDeviceCommand(string Token)
    : IRequestResult<UnregisterPushDeviceCommand, Unit>;

public sealed class UnregisterPushDeviceCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<UnregisterPushDeviceCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UnregisterPushDeviceCommand request, CancellationToken cancellationToken = default)
    {
        if (!Recipient.TryGet(currentUser, out var userId, out var staffId))
            return Result<Unit>.Failure("Authentication required.", 401);

        var token = request.Token?.Trim() ?? "";

        // Only the owner may unregister; idempotent when already gone.
        await context.PushDevices
            .Where(d => d.Token == token && d.UserId == userId && d.StaffId == staffId)
            .ExecuteDeleteAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

/// <summary>Marks one inbox entry read (e.g. when the push is tapped, using its <c>notificationId</c>).</summary>
public sealed record MarkNotificationReadCommand(Guid NotificationId)
    : IRequestResult<MarkNotificationReadCommand, Unit>;

public sealed class MarkNotificationReadCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<MarkNotificationReadCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken = default)
    {
        if (!Recipient.TryGet(currentUser, out var userId, out var staffId))
            return Result<Unit>.Failure("Authentication required.", 401);

        var notification = await context.Notifications.Own(userId, staffId)
            .FirstOrDefaultAsync(n => n.Id == request.NotificationId, cancellationToken);

        if (notification is null)
            return Result<Unit>.Failure("Notification not found.", 404);

        notification.MarkRead(DateTimeOffset.UtcNow);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

public sealed record MarkAllNotificationsReadCommand
    : IRequestResult<MarkAllNotificationsReadCommand, Unit>;

public sealed class MarkAllNotificationsReadCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<MarkAllNotificationsReadCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken = default)
    {
        if (!Recipient.TryGet(currentUser, out var userId, out var staffId))
            return Result<Unit>.Failure("Authentication required.", 401);

        var now = DateTimeOffset.UtcNow;
        await context.Notifications.Own(userId, staffId)
            .Where(n => n.ReadAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAtUtc, now), cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

public sealed record NotificationResponse(
    Guid NotificationId,
    NotificationTypeEnum Type,
    string Title,
    string Body,
    IReadOnlyDictionary<string, string> Data,
    bool IsRead,
    DateTimeOffset CreatedAtUtc);

public sealed record GetNotificationsResponse(
    IReadOnlyList<NotificationResponse> Notifications,
    int UnreadCount,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>The signed-in account's inbox, newest first, with the unread badge count.</summary>
public sealed record GetNotificationsQuery(bool UnreadOnly = false, int Page = 1, int PageSize = 20)
    : IRequestResult<GetNotificationsQuery, GetNotificationsResponse>;

public sealed class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
{
    public GetNotificationsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetNotificationsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetNotificationsQuery, GetNotificationsResponse>
{
    public async Task<Result<GetNotificationsResponse>> Handle(GetNotificationsQuery request, CancellationToken cancellationToken = default)
    {
        if (!Recipient.TryGet(currentUser, out var userId, out var staffId))
            return Result<GetNotificationsResponse>.Failure("Authentication required.", 401);

        var mine = context.Notifications.AsNoTracking().Own(userId, staffId);
        var unreadCount = await mine.CountAsync(n => n.ReadAtUtc == null, cancellationToken);

        var query = request.UnreadOnly ? mine.Where(n => n.ReadAtUtc == null) : mine;
        var totalCount = request.UnreadOnly ? unreadCount : await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(n => new { n.Id, n.Type, n.Title, n.Body, n.DataJson, n.ReadAtUtc, n.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        var items = rows.Select(n => new NotificationResponse(
                n.Id, n.Type, n.Title, n.Body,
                string.IsNullOrEmpty(n.DataJson)
                    ? new Dictionary<string, string>()
                    : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(n.DataJson) ?? new Dictionary<string, string>(),
                n.ReadAtUtc != null, n.CreatedAtUtc))
            .ToList();

        return Result<GetNotificationsResponse>.Success(new GetNotificationsResponse(
            items, unreadCount, request.Page, request.PageSize, totalCount));
    }
}

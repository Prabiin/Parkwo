using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;

namespace ParkingApp.Application.Notifications;

/// <summary>
/// What a notification says and where a tap should lead. <see cref="Data"/>
/// travels as FCM data (strings only), and the app reads <c>type</c> plus the
/// ids in it to open the right screen.
/// </summary>
public sealed record NotificationMessage(
    Domain.Common.Enums.NotificationTypeEnum Type,
    string Title,
    string Body,
    IReadOnlyDictionary<string, string>? Data = null);

/// <summary>
/// Queues notifications for riders, owners and gate staff.
/// <para>
/// Like the audit writer, it only adds rows to the caller's unit of work:
/// the notification is saved by the caller's own <c>SaveChangesAsync</c>,
/// together with the change it announces, and delivered by the notification
/// job afterwards. A request therefore never waits on Firebase, and an
/// announcement can never outlive a change that rolled back.
/// </para>
/// </summary>
public interface INotificationWriter
{
    /// <summary>To a rider or owner account.</summary>
    void ToUser(Guid userId, NotificationMessage message);

    /// <summary>To every active staff member assigned to the facility.</summary>
    Task ToFacilityStaffAsync(Guid facilityId, NotificationMessage message, CancellationToken cancellationToken = default);

    /// <summary>
    /// To whoever owns the provider: the individual owner, or the owner of the
    /// owning organization.
    /// </summary>
    Task ToProviderOwnerAsync(Guid providerId, NotificationMessage message, CancellationToken cancellationToken = default);

    /// <summary>Queues one inbox row per user; the caller saves the batch.</summary>
    void ToUsers(IEnumerable<Guid> userIds, NotificationMessage message, Guid? campaignId = null);

    /// <summary>Queues one inbox row per staff member; the caller saves the batch.</summary>
    void ToStaff(IEnumerable<Guid> staffIds, NotificationMessage message, Guid? campaignId = null);
}

public sealed class NotificationWriter(IApplicationDbContext context) : INotificationWriter
{
    public void ToUser(Guid userId, NotificationMessage message)
        => context.Notifications.Add(Notification.ForUser(
            userId, message.Type, message.Title, message.Body, Serialize(message), DateTimeOffset.UtcNow));

    public async Task ToFacilityStaffAsync(Guid facilityId, NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var staffIds = await context.Staffs.AsNoTracking()
            .Where(s => s.FacilityId == facilityId && s.IsActive && !s.IsDeleted)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var data = Serialize(message);
        foreach (var staffId in staffIds)
            context.Notifications.Add(Notification.ForStaff(staffId, message.Type, message.Title, message.Body, data, now));
    }

    public async Task ToProviderOwnerAsync(Guid providerId, NotificationMessage message, CancellationToken cancellationToken = default)
    {
        var ownerId = await context.ParkingProviders.AsNoTracking()
            .Where(p => p.Id == providerId)
            .Select(p => p.OwnerUserId ?? (p.OwnerOrganization != null ? (Guid?)p.OwnerOrganization.OwnerUserId : null))
            .FirstOrDefaultAsync(cancellationToken);

        if (ownerId is { } userId)
            ToUser(userId, message);
    }

    public void ToUsers(IEnumerable<Guid> userIds, NotificationMessage message, Guid? campaignId = null)
    {
        var data = Serialize(message);
        var now = DateTimeOffset.UtcNow;
        foreach (var userId in userIds)
            context.Notifications.Add(Notification.ForUser(userId, message.Type, message.Title, message.Body, data, now, campaignId));
    }

    public void ToStaff(IEnumerable<Guid> staffIds, NotificationMessage message, Guid? campaignId = null)
    {
        var data = Serialize(message);
        var now = DateTimeOffset.UtcNow;
        foreach (var staffId in staffIds)
            context.Notifications.Add(Notification.ForStaff(staffId, message.Type, message.Title, message.Body, data, now, campaignId));
    }

    /// <summary>The data payload always carries the type, so the app can route without parsing text.</summary>
    public static string Serialize(NotificationMessage message)
    {
        var data = new Dictionary<string, string>(message.Data ?? new Dictionary<string, string>())
        {
            ["type"] = ((int)message.Type).ToString()
        };
        return JsonSerializer.Serialize(data);
    }
}

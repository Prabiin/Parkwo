using ParkingApp.Domain.Common.Base;

namespace ParkingApp.Domain;

/// <summary>
/// A promotional or informational image shown in the rider app's home-screen
/// carousel. Managed from BackOffice; riders only ever read the banners that
/// are live right now (see <see cref="IsLiveAt"/>).
/// <para>
/// The image is a single required picture stored in object storage. The
/// optional <see cref="StartsAtUtc"/> / <see cref="EndsAtUtc"/> window lets a
/// banner be scheduled ahead of time and expire on its own, so nobody has to
/// remember to switch a campaign off.
/// </para>
/// </summary>
public class Banner : AuditableEntity
{
    public string Title { get; set; } = default!;

    public string? Description { get; set; }

    /// <summary>
    /// Where tapping the banner leads: an https URL or an in-app deep link.
    /// Null for a banner that is only informational.
    /// </summary>
    public string? LinkUrl { get; set; }

    public string ImageFileName { get; set; } = default!;
    public string ImageUrl { get; set; } = default!;
    public string ImageContentType { get; set; } = default!;
    public long ImageSizeInBytes { get; set; }

    /// <summary>Position in the carousel, lowest first.</summary>
    public int SortOrder { get; set; }

    /// <summary>The publish toggle. An inactive banner is never shown, whatever its window.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>First moment the banner may be shown. Null means "already started".</summary>
    public DateTimeOffset? StartsAtUtc { get; set; }

    /// <summary>Moment the banner stops being shown. Null means "no end".</summary>
    public DateTimeOffset? EndsAtUtc { get; set; }

    /// <summary>Soft delete: the row stays for history, riders and BackOffice lists stop seeing it.</summary>
    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    /// <summary>
    /// True when riders should see this banner at <paramref name="nowUtc"/>:
    /// active, not deleted, and inside its schedule window (start inclusive,
    /// end exclusive).
    /// </summary>
    public bool IsLiveAt(DateTimeOffset nowUtc)
        => IsActive
           && !IsDeleted
           && (StartsAtUtc is null || StartsAtUtc <= nowUtc)
           && (EndsAtUtc is null || nowUtc < EndsAtUtc);
}

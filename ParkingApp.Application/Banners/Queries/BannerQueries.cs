using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.Banners.Queries;

public sealed record BannerResponse(
    Guid BannerId,
    string Title,
    string? Description,
    string? LinkUrl,
    string ImageUrl,
    int SortOrder,
    bool IsActive,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc,
    bool IsLive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

public sealed record GetBannersResponse(IReadOnlyList<BannerResponse> Banners);

/// <summary>
/// BackOffice list of every banner that has not been deleted, in carousel
/// order. <see cref="IsActive"/> narrows to the publish toggle; each row also
/// says whether it is live right now, so a scheduled or expired banner is
/// obvious at a glance.
/// </summary>
public sealed record GetBannersQuery(bool? IsActive)
    : IRequestResult<GetBannersQuery, GetBannersResponse>;

public sealed class GetBannersQueryHandler(IApplicationDbContext context, IImageUrlResolver imageUrls)
    : IRequestResultHandler<GetBannersQuery, GetBannersResponse>
{
    public async Task<Result<GetBannersResponse>> Handle(GetBannersQuery request, CancellationToken cancellationToken = default)
    {
        var query = context.Banners.AsNoTracking().Where(b => !b.IsDeleted);

        if (request.IsActive is { } isActive)
            query = query.Where(b => b.IsActive == isActive);

        var banners = await query
            .OrderBy(b => b.SortOrder)
            .ThenByDescending(b => b.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var items = banners.Select(b => new BannerResponse(
                b.Id, b.Title, b.Description, b.LinkUrl, imageUrls.Resolve(b.ImageUrl)!, b.SortOrder, b.IsActive,
                b.StartsAtUtc, b.EndsAtUtc, b.IsLiveAt(now), b.CreatedAtUtc, b.UpdatedAtUtc))
            .ToList();

        return Result<GetBannersResponse>.Success(new GetBannersResponse(items));
    }
}

/// <summary>BackOffice detail of one banner, used to populate the edit page.</summary>
public sealed record GetBannerByIdQuery(Guid BannerId)
    : IRequestResult<GetBannerByIdQuery, BannerResponse>;

public sealed class GetBannerByIdQueryHandler(IApplicationDbContext context, IImageUrlResolver imageUrls)
    : IRequestResultHandler<GetBannerByIdQuery, BannerResponse>
{
    public async Task<Result<BannerResponse>> Handle(GetBannerByIdQuery request, CancellationToken cancellationToken = default)
    {
        var b = await context.Banners.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.BannerId && !x.IsDeleted, cancellationToken);

        if (b is null)
            return Result<BannerResponse>.Failure("Banner not found.", 404);

        return Result<BannerResponse>.Success(new BannerResponse(
            b.Id, b.Title, b.Description, b.LinkUrl, imageUrls.Resolve(b.ImageUrl)!, b.SortOrder, b.IsActive,
            b.StartsAtUtc, b.EndsAtUtc, b.IsLiveAt(DateTimeOffset.UtcNow), b.CreatedAtUtc, b.UpdatedAtUtc));
    }
}

public sealed record ActiveBannerResponse(
    Guid BannerId,
    string Title,
    string? Description,
    string? LinkUrl,
    string ImageUrl);

public sealed record GetActiveBannersResponse(IReadOnlyList<ActiveBannerResponse> Banners);

/// <summary>
/// Rider-facing: the banners live right now, in carousel order. Only the
/// fields the app renders are returned — scheduling and audit columns are
/// BackOffice concerns.
/// </summary>
public sealed record GetActiveBannersQuery
    : IRequestResult<GetActiveBannersQuery, GetActiveBannersResponse>;

public sealed class GetActiveBannersQueryHandler(IApplicationDbContext context, IImageUrlResolver imageUrls)
    : IRequestResultHandler<GetActiveBannersQuery, GetActiveBannersResponse>
{
    public async Task<Result<GetActiveBannersResponse>> Handle(GetActiveBannersQuery request, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        // Same rule as Banner.IsLiveAt, written out so it runs in SQL.
        var items = await context.Banners.AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted
                        && (b.StartsAtUtc == null || b.StartsAtUtc <= now)
                        && (b.EndsAtUtc == null || now < b.EndsAtUtc))
            .OrderBy(b => b.SortOrder)
            .ThenByDescending(b => b.CreatedAtUtc)
            .Select(b => new ActiveBannerResponse(b.Id, b.Title, b.Description, b.LinkUrl, b.ImageUrl))
            .ToListAsync(cancellationToken);

        // Stored URLs carry the upload-time host; rewrite them for this caller.
        items = items.Select(b => b with { ImageUrl = imageUrls.Resolve(b.ImageUrl)! }).ToList();

        return Result<GetActiveBannersResponse>.Success(new GetActiveBannersResponse(items));
    }
}

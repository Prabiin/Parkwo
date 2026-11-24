using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;

namespace ParkingApp.Application.Banners.Commands.Delete;

/// <summary>
/// BackOffice-only: soft-deletes a banner. Riders stop seeing it immediately;
/// the row and its picture are kept so the history of what was shown survives.
/// </summary>
public sealed record DeleteBannerCommand(Guid BannerId)
    : IRequestResult<DeleteBannerCommand, Unit>;

public sealed class DeleteBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<DeleteBannerCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteBannerCommand request, CancellationToken cancellationToken = default)
    {
        var banner = await context.Banners
            .FirstOrDefaultAsync(b => b.Id == request.BannerId && !b.IsDeleted, cancellationToken);

        if (banner is null)
            return Result<Unit>.Failure("Banner not found.", 404);

        var now = DateTimeOffset.UtcNow;
        banner.IsDeleted = true;
        banner.IsActive = false;
        banner.DeletedAtUtc = now;
        banner.UpdatedAtUtc = now;
        banner.UpdatedBy = currentUser.UserId;

        await audit.RecordAsync("Delete", nameof(Banner), banner.Id, $"Deleted banner \"{banner.Title}\".", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

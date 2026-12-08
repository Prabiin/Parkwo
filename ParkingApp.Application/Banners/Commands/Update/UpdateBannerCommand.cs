using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Domain;

namespace ParkingApp.Application.Banners.Commands.Update;

/// <summary>
/// BackOffice-only: replaces a banner's fields in one multipart request. The
/// picture is optional here — when no new one is sent the current picture is
/// kept; when one is sent it replaces the old one, which is then removed from
/// storage.
/// </summary>
public sealed record UpdateBannerCommand(
    Guid BannerId,
    string Title,
    string? Description,
    string? LinkUrl,
    int SortOrder,
    bool IsActive,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc,
    BannerImageUpload? NewImage)
    : IRequestResult<UpdateBannerCommand, Unit>;

public sealed class UpdateBannerCommandValidator : AbstractValidator<UpdateBannerCommand>
{
    public UpdateBannerCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.LinkUrl).MaximumLength(500);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(x => x.StartsAtUtc)
            .When(x => x.StartsAtUtc.HasValue && x.EndsAtUtc.HasValue)
            .WithMessage("End time must be after the start time.");
    }
}

public sealed class UpdateBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IFileStorage storage,
    UploadSettings upload,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<UpdateBannerCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdateBannerCommand request, CancellationToken cancellationToken = default)
    {
        var banner = await context.Banners
            .FirstOrDefaultAsync(b => b.Id == request.BannerId && !b.IsDeleted, cancellationToken);

        if (banner is null)
            return Result<Unit>.Failure("Banner not found.", 404);

        string? replacedImageUrl = null;

        if (request.NewImage is { } image)
        {
            var error = UploadValidation.ValidateImage(image.FileName, image.Length, upload);
            if (error is not null)
                return Result<Unit>.Failure(error, 400);

            StoredFile stored;
            await using (var stream = image.Content)
            {
                stored = await storage.SaveAsync(stream, image.FileName, image.ContentType, StorageKeys.BannerImages, cancellationToken);
            }

            replacedImageUrl = banner.ImageUrl;
            banner.ImageFileName = stored.FileName;
            banner.ImageUrl = stored.Key;
            banner.ImageContentType = stored.ContentType;
            banner.ImageSizeInBytes = stored.SizeInBytes;
        }

        banner.Title = request.Title.Trim();
        banner.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        banner.LinkUrl = string.IsNullOrWhiteSpace(request.LinkUrl) ? null : request.LinkUrl.Trim();
        banner.SortOrder = request.SortOrder;
        banner.IsActive = request.IsActive;
        banner.StartsAtUtc = request.StartsAtUtc;
        banner.EndsAtUtc = request.EndsAtUtc;
        banner.UpdatedAtUtc = DateTimeOffset.UtcNow;
        banner.UpdatedBy = currentUser.UserId;

        await audit.RecordAsync("Update", nameof(Banner), banner.Id,
            $"Updated banner \"{banner.Title}\" (active: {banner.IsActive}{(replacedImageUrl is null ? "" : ", image replaced")}).",
            cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        // Best-effort: the row already points at the new picture.
        if (replacedImageUrl is not null)
            await storage.DeleteAsync(replacedImageUrl, cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

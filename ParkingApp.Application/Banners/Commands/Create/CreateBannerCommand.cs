using FluentValidation;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Domain;

namespace ParkingApp.Application.Banners.Commands.Create;

/// <summary>
/// BackOffice-only: adds a banner to the rider home carousel. Fields and the
/// picture arrive in one multipart request; the picture is required, because a
/// banner without one has nothing to show.
/// </summary>
public sealed record CreateBannerCommand(
    string Title,
    string? Description,
    string? LinkUrl,
    int SortOrder,
    bool IsActive,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc,
    BannerImageUpload? Image)
    : IRequestResult<CreateBannerCommand, Guid>;

public sealed class CreateBannerCommandValidator : AbstractValidator<CreateBannerCommand>
{
    public CreateBannerCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.LinkUrl).MaximumLength(500);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(x => x.StartsAtUtc)
            .When(x => x.StartsAtUtc.HasValue && x.EndsAtUtc.HasValue)
            .WithMessage("End time must be after the start time.");
        RuleFor(x => x.Image).NotNull().WithMessage("A banner image is required.");
    }
}

public sealed class CreateBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IFileStorage storage,
    UploadSettings upload,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<CreateBannerCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBannerCommand request, CancellationToken cancellationToken = default)
    {
        var image = request.Image!;

        var error = UploadValidation.ValidateImage(image.FileName, image.Length, upload);
        if (error is not null)
            return Result<Guid>.Failure(error, 400);

        StoredFile stored;
        await using (var stream = image.Content)
        {
            stored = await storage.SaveAsync(stream, image.FileName, image.ContentType, StorageKeys.BannerImages, cancellationToken);
        }

        var banner = new Banner
        {
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            LinkUrl = string.IsNullOrWhiteSpace(request.LinkUrl) ? null : request.LinkUrl.Trim(),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            StartsAtUtc = request.StartsAtUtc,
            EndsAtUtc = request.EndsAtUtc,
            ImageFileName = stored.FileName,
            ImageUrl = stored.Key,
            ImageContentType = stored.ContentType,
            ImageSizeInBytes = stored.SizeInBytes,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = currentUser.UserId
        };

        context.Banners.Add(banner);
        await audit.RecordAsync("Create", nameof(Banner), banner.Id, $"Created banner \"{banner.Title}\".", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(banner.Id);
    }
}

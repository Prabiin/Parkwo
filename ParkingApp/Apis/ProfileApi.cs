using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Common.Models;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Profile.Commands.Update;
using ParkingApp.Application.Profile.Queries.GetProfile;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis;

public class ProfileApi : EndpointGroupBase
{

    public override void Map(IEndpointRouteBuilder app)
    {
        app.MapGroup("profile")
            .MapGet(GetProfile, "", "")
            .MapGet(GetProfileInit, "init", "")
            .MapPut(UpdateProfile, "", "")
            .MapPost(UploadPicture, "picture", "", disableAntiforgery: true)
            .RequireAuthorization();
    }

    private static IResult GetProfileInit()
        => Results.Ok(new { Genders = ListModel<GenderEnum>.FromEnum() });

    private static async Task<IResult> GetProfile(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetProfileQuery, GetProfileResponse>(sender,
            new GetProfileQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> UpdateProfile(ISender sender, IServiceProvider serviceProvider,
        UpdateProfileCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<UpdateProfileCommand, Guid>(sender,
            request, serviceProvider, cancellationToken);

    private static async Task<IResult> UploadPicture(IFormFile file,
        IApplicationDbContext context, ICurrentUserService currentUser, IFileStorage storage,
        IImageUrlResolver imageUrls, UploadSettings upload, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Results.Unauthorized();

        var user = await context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return Results.NotFound();

        var fileError = UploadValidation.ValidateImage(file.FileName, file.Length, upload);
        if (fileError is not null)
            return Results.BadRequest(new { Errors = new[] { fileError } });

        await using var stream = file.OpenReadStream();
        var stored = await storage.SaveAsync(stream, file.FileName, file.ContentType, StorageKeys.ProfileImages, cancellationToken);

        var previousUrl = user.ProfileImageUrl;
        user.ProfileImageUrl = stored.Key;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await context.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(previousUrl) && previousUrl != stored.Key)
        {
            try
            {
                await storage.DeleteAsync(previousUrl, cancellationToken);
            }
            catch
            {
                // Best effort: the profile already points at the new picture.
            }
        }

        return Results.Ok(new { ProfileImageUrl = imageUrls.Resolve(user.ProfileImageUrl) });
    }
}
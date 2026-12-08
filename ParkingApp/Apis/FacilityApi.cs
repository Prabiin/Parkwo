using Microsoft.EntityFrameworkCore;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Application.Facilities;
using ParkingApp.Application.Facilities.Commands.Create;
using ParkingApp.Application.Facilities.Queries.GetAllFacilityLocations;
using ParkingApp.Application.Facilities.Commands.CreateReview;
using ParkingApp.Application.Facilities.Commands.UpdateCapacity;
using ParkingApp.Application.Facilities.Queries.GetFacilityAvailability;
using ParkingApp.Application.Facilities.Queries.GetFacilityLiveStatus;
using ParkingApp.Application.Facilities.Queries.GetNearbyFacilities;
using ParkingApp.Application.Facilities.Queries.GetParkingFacilities;
using ParkingApp.Application.Facilities.Queries.GetParkingFacilityById;
using ParkingApp.Application.Facilities.Queries.GetParkingFacilityReviews;
using ParkingApp.Application.Facilities.Queries.GetPublicFacilityDetail;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure.Auth;

namespace ParkingApp.Api.Apis;

public class FacilityApi : EndpointGroupBase
{

    public override void Map(IEndpointRouteBuilder app)
    {
        app.MapGroup("facilities")
            .MapPost(CreateFacility, "", "")
            .MapGet(ListFacilities, "", "")
            .MapGet(ListNearbyFacilities, "nearby", "")
            .MapGet(ListAllFacilityLocations, "locations", "")
            .MapGet(GetFacilityById, "{facilityId}", "")
            // Rider "View details": richer than the pin popup (description,
            // gallery, per-type rate) and Verified-only, so riders never see a
            // lot the owner is still setting up.
            .MapGet(GetPublicFacilityDetail, "{facilityId}/detail", "")
            // Rider availability grid: the hourly slots a rider can tap through
            // on the booking screen, for a day or one exact window.
            .MapGet(GetFacilityAvailability, "{facilityId}/availability", "")
            // Owner's live panel: occupied / reserved / on hold / available per
            // vehicle type, plus revenue today, this month and all time.
            .MapGet(GetFacilityLiveStatus, "{facilityId}/live-status", "")
            .MapPut(UpdateCapacity, "{facilityId}/capacity", "")
            .MapPost(UploadImages, "{facilityId}/images", "", disableAntiforgery: true)
            .MapPost(CreateReview, "{facilityId}/reviews", "")
            .MapGet(ListReviews, "{facilityId}/reviews", "")
            .RequireAuthorization(ProfileCompleteRequirement.PolicyName);
    }

    private static async Task<IResult> CreateFacility(ISender sender, IServiceProvider serviceProvider,
        CreateParkingFacilityCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<CreateParkingFacilityCommand, Guid>(sender,
            request, serviceProvider, cancellationToken);

    private static async Task<IResult> ListFacilities(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetParkingFacilitiesQuery, GetParkingFacilitiesResponse>(sender,
            new GetParkingFacilitiesQuery(), serviceProvider, cancellationToken);

    private static async Task<IResult> GetFacilityLiveStatus(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetFacilityLiveStatusQuery, GetFacilityLiveStatusResponse>(sender,
            new GetFacilityLiveStatusQuery(facilityId), serviceProvider, cancellationToken);

    private static async Task<IResult> GetFacilityById(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetParkingFacilityByIdQuery, GetParkingFacilityByIdResponse>(sender,
            new GetParkingFacilityByIdQuery(facilityId), serviceProvider, cancellationToken);

    private static async Task<IResult> UpdateCapacity(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, UpdateFacilityCapacityCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<UpdateFacilityCapacityCommand, Unit>(sender,
            request with { FacilityId = facilityId }, serviceProvider, cancellationToken);

    private static async Task<IResult> ListNearbyFacilities(ISender sender, IServiceProvider serviceProvider,
        double latitude, double longitude, VehicleTypeEnum? vehicleType, string? query,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetNearbyFacilitiesQuery, GetNearbyFacilitiesResponse>(sender,
            new GetNearbyFacilitiesQuery(latitude, longitude, vehicleType, query),
            serviceProvider, cancellationToken);

    private static async Task<IResult> ListAllFacilityLocations(ISender sender, IServiceProvider serviceProvider,
        VehicleTypeEnum? vehicleType, bool? includeFree, string? query, CancellationToken cancellationToken)
        => await ExecuteQuery<GetAllFacilityLocationsQuery, GetAllFacilityLocationsResponse>(sender,
            new GetAllFacilityLocationsQuery(vehicleType, includeFree ?? true, query), serviceProvider, cancellationToken);

    private static async Task<IResult> GetFacilityAvailability(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, VehicleTypeEnum? vehicleType, DateOnly? date, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
        // vehicleType is required; a missing one falls through as the undefined
        // zero value and the query validator rejects it with the usual 400 body.
        => await ExecuteQuery<GetFacilityAvailabilityQuery, GetFacilityAvailabilityResponse>(sender,
            new GetFacilityAvailabilityQuery(facilityId, vehicleType ?? default, date, fromUtc, toUtc),
            serviceProvider, cancellationToken);

    private static async Task<IResult> GetPublicFacilityDetail(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, VehicleTypeEnum? vehicleType, CancellationToken cancellationToken)
        => await ExecuteQuery<GetPublicFacilityDetailQuery, GetPublicFacilityDetailResponse>(sender,
            new GetPublicFacilityDetailQuery(facilityId, vehicleType), serviceProvider, cancellationToken);

    private static async Task<IResult> CreateReview(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, CreateParkingFacilityReviewCommand request, CancellationToken cancellationToken)
        => await ExecuteCommand<CreateParkingFacilityReviewCommand, Guid>(sender,
            request with { FacilityId = facilityId }, serviceProvider, cancellationToken);

    private static async Task<IResult> ListReviews(ISender sender, IServiceProvider serviceProvider,
        Guid facilityId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetParkingFacilityReviewsQuery, GetParkingFacilityReviewsResponse>(sender,
            new GetParkingFacilityReviewsQuery(facilityId), serviceProvider, cancellationToken);

    private static async Task<IResult> UploadImages(Guid facilityId, IFormFileCollection files,
        IApplicationDbContext context, ICurrentUserService currentUser, IFileStorage storage,
        IImageUrlResolver imageUrls, UploadSettings upload, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Results.Unauthorized();

        var facility = await context.ParkingFacilities
            .AsNoTracking()
            .Select(f => new { f.Id, f.ProviderId })
            .FirstOrDefaultAsync(f => f.Id == facilityId, cancellationToken);

        if (facility is null)
            return Results.NotFound();

        if (!await ProviderOwnership.IsOwnerAsync(context, userId.Value, facility.ProviderId, cancellationToken))
            return Results.Forbid();

        if (files.Count == 0)
            return Results.BadRequest(new { Errors = new[] { "At least one image is required." } });

        foreach (var file in files)
        {
            var fileError = UploadValidation.ValidateImage(file.FileName, file.Length, upload);
            if (fileError is not null)
                return Results.BadRequest(new { Errors = new[] { fileError } });
        }

        var currentMaxOrder = await context.ParkingFacilityImages
            .Where(i => i.FacilityId == facilityId)
            .Select(i => (int?)i.SortOrder)
            .MaxAsync(cancellationToken) ?? -1;

        var images = new List<ParkingFacilityImage>();

        foreach (var file in files)
        {
            await using var stream = file.OpenReadStream();
            var stored = await storage.SaveAsync(stream, file.FileName, file.ContentType, StorageKeys.FacilityImages, cancellationToken);

            currentMaxOrder++;

            images.Add(new ParkingFacilityImage
            {
                FacilityId = facilityId,
                FileName = stored.FileName,
                Url = stored.Key,
                ContentType = stored.ContentType,
                SizeInBytes = stored.SizeInBytes,
                SortOrder = currentMaxOrder,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
        }

        context.ParkingFacilityImages.AddRange(images);
        await context.SaveChangesAsync(cancellationToken);

        var items = images
            .Select(i => new ParkingFacilityImageResponse(
                i.Id, imageUrls.Resolve(i.Url)!, i.FileName, i.ContentType, i.SizeInBytes, i.SortOrder))
            .ToList();

        return Results.Ok(new { Images = items });
    }
}

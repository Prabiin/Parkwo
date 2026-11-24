using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.BackOffice.Commands.DeleteReview;
using ParkingApp.Application.BackOffice.Queries.GetReviews;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;

namespace ParkingApp.Api.Apis.BackOffice.Reviews;

/// <summary>
/// BackOffice review insight and moderation: browse reviews with a rating
/// summary, and remove abusive ones.
/// </summary>
public class BackOfficeReviewsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("reviews", List)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Reviews", "List");
        group.MapGet("reviews/{reviewId:guid}", Detail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Reviews", "View");
        group.MapDelete("reviews/{reviewId:guid}", Delete)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Reviews", "Delete");
    }

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        Guid? facilityId, Guid? providerId, int? minRating, int? maxRating, bool? hasComment,
        string? search, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? page, int? pageSize,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetReviewsQuery, GetReviewsResponse>(sender,
            new GetReviewsQuery(facilityId, providerId, minRating, maxRating, hasComment, search, fromUtc, toUtc,
                page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static async Task<IResult> Detail(ISender sender, IServiceProvider serviceProvider,
        Guid reviewId, CancellationToken cancellationToken)
        => await ExecuteQuery<GetReviewByIdQuery, ReviewListItemResponse>(sender,
            new GetReviewByIdQuery(reviewId), serviceProvider, cancellationToken);

    private static async Task<IResult> Delete(ISender sender, IServiceProvider serviceProvider,
        Guid reviewId, CancellationToken cancellationToken)
        => await ExecuteCommand<DeleteReviewCommand, Unit>(sender,
            new DeleteReviewCommand(reviewId), serviceProvider, cancellationToken);
}

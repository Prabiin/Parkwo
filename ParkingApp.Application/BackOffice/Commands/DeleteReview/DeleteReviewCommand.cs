using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;

namespace ParkingApp.Application.BackOffice.Commands.DeleteReview;

/// <summary>
/// BackOffice moderation: removes an abusive or fake review and recomputes the
/// facility's rating from the reviews that remain. The review's content is
/// copied into the audit entry, because the row itself is gone afterwards.
/// </summary>
public sealed record DeleteReviewCommand(Guid ReviewId)
    : IRequestResult<DeleteReviewCommand, Unit>;

public sealed class DeleteReviewCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<DeleteReviewCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteReviewCommand request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var review = await context.ParkingFacilityReviews
            .Include(r => r.Facility)
            .Where(r => providerId == null || r.Facility!.ProviderId == providerId)
            .FirstOrDefaultAsync(r => r.Id == request.ReviewId, cancellationToken);

        if (review is null)
            return Result<Unit>.Failure("Review not found.", 404);

        var facility = review.Facility!;

        // Recompute from the source rows rather than reversing the running
        // average: the stored average is rounded, so un-averaging it drifts.
        var remaining = await context.ParkingFacilityReviews
            .Where(r => r.FacilityId == facility.Id && r.Id != review.Id)
            .Select(r => r.Rating)
            .ToListAsync(cancellationToken);

        var (average, count) = ReviewRating.Aggregate(remaining);
        facility.AverageRating = average;
        facility.RatingCount = count;
        facility.UpdatedAtUtc = DateTimeOffset.UtcNow;

        context.ParkingFacilityReviews.Remove(review);

        await audit.RecordAsync("Delete", nameof(ParkingFacilityReview), review.Id,
            $"Deleted {review.Rating}-star review by user {review.AuthorId} on \"{facility.Name}\". " +
            $"Comment: {(string.IsNullOrWhiteSpace(review.Comment) ? "(none)" : review.Comment)}",
            cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}

/// <summary>The facility rating rule: average to one decimal place, null when there are no reviews.</summary>
public static class ReviewRating
{
    public static (double? Average, int Count) Aggregate(IReadOnlyCollection<int> ratings)
        => ratings.Count == 0
            ? (null, 0)
            : (Math.Round(ratings.Average(), 1), ratings.Count);
}

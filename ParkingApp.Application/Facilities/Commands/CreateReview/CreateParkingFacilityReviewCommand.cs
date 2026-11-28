using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Facilities.Commands.CreateReview;

public sealed record CreateParkingFacilityReviewCommand(
    Guid FacilityId,
    int Rating,
    string? Comment)
    : IRequestResult<CreateParkingFacilityReviewCommand, Guid>;

public sealed class CreateParkingFacilityReviewCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    INotificationWriter notifications)
    : IRequestResultHandler<CreateParkingFacilityReviewCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateParkingFacilityReviewCommand request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
            return Result<Guid>.Failure("Authentication required.", 401);

        var facility = await context.ParkingFacilities
            .FirstOrDefaultAsync(f => f.Id == request.FacilityId, cancellationToken);

        if (facility is null)
            return Result<Guid>.Failure("Parking facility not found.", 404);

        if (facility.ApprovalStatus != ApprovalStatusEnum.Verified)
            return Result<Guid>.Failure(
                "This facility must be verified before it can be reviewed.");

        // The lot's own people cannot rate it: the individual owner, or anyone
        // in the owning organization (owner, admin or monitor alike).
        var isOwnSide = await context.ParkingProviders
            .AnyAsync(p => p.Id == facility.ProviderId
                           && (p.OwnerUserId == userId
                               || (p.OwnerOrganizationId != null
                                   && context.UserOrganizations.Any(m =>
                                       m.OrganizationId == p.OwnerOrganizationId
                                       && m.UserId == userId))),
                cancellationToken);

        if (isOwnSide)
            return Result<Guid>.Failure(
                "You can't review a parking lot you own or manage.", 403);

        // Only riders who actually parked here may review: at least one stay
        // that was paid for and closed at the exit gate.
        var hasCompletedStay = await context.Bookings
            .AnyAsync(b => b.UserId == userId
                           && b.FacilityId == request.FacilityId
                           && b.Status == BookingStatusEnum.Completed
                           && context.Payments.Any(p => p.BookingId == b.Id
                                                        && p.Status == PaymentStatusEnum.Completed),
                cancellationToken);

        if (!hasCompletedStay)
            return Result<Guid>.Failure(
                "You can review this parking after you've completed a paid stay here.", 403);

        var alreadyReviewed = await context.ParkingFacilityReviews
            .AnyAsync(r => r.FacilityId == request.FacilityId && r.AuthorId == userId, cancellationToken);

        if (alreadyReviewed)
            return Result<Guid>.Failure(
                "You have already reviewed this facility.", 409);

        var review = new ParkingFacilityReview
        {
            FacilityId = request.FacilityId,
            AuthorId = userId.Value,
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        var previousCount = facility.RatingCount;
        var newCount = previousCount + 1;
        var previousAverage = facility.AverageRating ?? 0;
        var newAverage = Math.Round((previousAverage * previousCount + request.Rating) / newCount, 1);

        facility.AverageRating = newAverage;
        facility.RatingCount = newCount;

        context.ParkingFacilityReviews.Add(review);
        await notifications.ToProviderOwnerAsync(facility.ProviderId,
            NotificationMessages.NewReview(facility, request.Rating), cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(review.Id);
    }
}
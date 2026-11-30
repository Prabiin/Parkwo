using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetReviews;

public sealed record ReviewListItemResponse(
    Guid ReviewId,
    Guid FacilityId,
    string FacilityName,
    Guid ProviderId,
    Guid AuthorId,
    string? AuthorName,
    string? AuthorPhone,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

/// <summary>Count and average over the filtered set, plus how many reviews gave each star (index 0 = 1 star).</summary>
public sealed record ReviewSummaryResponse(
    int TotalReviews,
    double? AverageRating,
    IReadOnlyList<int> RatingDistribution);

public sealed record GetReviewsResponse(
    IReadOnlyList<ReviewListItemResponse> Reviews,
    ReviewSummaryResponse Summary,
    int Page,
    int PageSize,
    int TotalCount);

/// <summary>
/// BackOffice list of facility reviews, newest first. Filter by facility or
/// provider, by star range (e.g. 1–2 for the "unhappy riders" queue), by
/// whether there is a written comment, or by text in the comment / author.
/// </summary>
public sealed record GetReviewsQuery(
    Guid? FacilityId,
    Guid? ProviderId,
    int? MinRating,
    int? MaxRating,
    bool? HasComment,
    string? Search,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    int Page = 1,
    int PageSize = 20)
    : IRequestResult<GetReviewsQuery, GetReviewsResponse>;

public sealed class GetReviewsQueryValidator : AbstractValidator<GetReviewsQuery>
{
    public GetReviewsQueryValidator()
    {
        RuleFor(x => x.MinRating).InclusiveBetween(1, 5).When(x => x.MinRating.HasValue);
        RuleFor(x => x.MaxRating).InclusiveBetween(1, 5).When(x => x.MaxRating.HasValue);
        RuleFor(x => x.MaxRating)
            .GreaterThanOrEqualTo(x => x.MinRating)
            .When(x => x.MinRating.HasValue && x.MaxRating.HasValue);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.ToUtc)
            .GreaterThanOrEqualTo(x => x.FromUtc)
            .When(x => x.FromUtc.HasValue && x.ToUtc.HasValue);
    }
}

public sealed class GetReviewsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetReviewsQuery, GetReviewsResponse>
{
    public async Task<Result<GetReviewsResponse>> Handle(GetReviewsQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetReviewsResponse>.Failure("Unauthorized.", 401);

        var query = context.ParkingFacilityReviews.AsNoTracking();
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<GetReviewsResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(r => r.Facility!.ProviderId == scope.CustomerProviderId);
        }

        if (request.FacilityId is { } facilityId)
            query = query.Where(r => r.FacilityId == facilityId);
        if (request.ProviderId is { } providerId)
            query = query.Where(r => r.Facility!.ProviderId == providerId);
        if (request.MinRating is { } min)
            query = query.Where(r => r.Rating >= min);
        if (request.MaxRating is { } max)
            query = query.Where(r => r.Rating <= max);
        if (request.HasComment is { } hasComment)
            query = hasComment
                ? query.Where(r => r.Comment != null && r.Comment != "")
                : query.Where(r => r.Comment == null || r.Comment == "");
        if (request.FromUtc is { } from)
            query = query.Where(r => r.CreatedAtUtc >= from);
        if (request.ToUtc is { } to)
            query = query.Where(r => r.CreatedAtUtc <= to);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(r =>
                (r.Comment != null && r.Comment.ToLower().Contains(term))
                || (r.Author!.FullName != null && r.Author.FullName.ToLower().Contains(term))
                || r.Author.PhoneNumber.Contains(term)
                || r.Facility!.Name.ToLower().Contains(term));
        }

        var counts = await query
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var distribution = Enumerable.Range(1, 5)
            .Select(star => counts.Where(c => c.Rating == star).Sum(c => c.Count))
            .ToList();
        var total = counts.Sum(c => c.Count);
        double? average = total == 0
            ? null
            : Math.Round(counts.Sum(c => (double)c.Rating * c.Count) / total, 1);

        var items = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(r => new ReviewListItemResponse(
                r.Id,
                r.FacilityId,
                r.Facility!.Name,
                r.Facility.ProviderId,
                r.AuthorId,
                r.Author!.FullName,
                r.Author.PhoneNumber,
                r.Rating,
                r.Comment,
                r.CreatedAtUtc,
                r.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return Result<GetReviewsResponse>.Success(new GetReviewsResponse(
            items, new ReviewSummaryResponse(total, average, distribution), request.Page, request.PageSize, total));
    }
}

/// <summary>One review.</summary>
public sealed record GetReviewByIdQuery(Guid ReviewId)
    : IRequestResult<GetReviewByIdQuery, ReviewListItemResponse>;

public sealed class GetReviewByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetReviewByIdQuery, ReviewListItemResponse>
{
    public async Task<Result<ReviewListItemResponse>> Handle(GetReviewByIdQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<ReviewListItemResponse>.Failure("Unauthorized.", 401);

        var query = context.ParkingFacilityReviews.AsNoTracking().Where(r => r.Id == request.ReviewId);
        if (scope.AccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (scope.CustomerProviderId is null)
                return Result<ReviewListItemResponse>.Failure("Client account is not linked to a provider.", 403);
            query = query.Where(r => r.Facility!.ProviderId == scope.CustomerProviderId);
        }

        var review = await query
            .Select(r => new ReviewListItemResponse(
                r.Id,
                r.FacilityId,
                r.Facility!.Name,
                r.Facility.ProviderId,
                r.AuthorId,
                r.Author!.FullName,
                r.Author.PhoneNumber,
                r.Rating,
                r.Comment,
                r.CreatedAtUtc,
                r.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

        return review is null
            ? Result<ReviewListItemResponse>.Failure("Review not found.", 404)
            : Result<ReviewListItemResponse>.Success(review);
    }
}

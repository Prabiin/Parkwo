using FluentValidation;

namespace ParkingApp.Application.Bookings.Queries.GetMyBookings;

public sealed class GetMyBookingsQueryValidator : AbstractValidator<GetMyBookingsQuery>
{
    public const int MaxPageSize = 50;

    public GetMyBookingsQueryValidator()
    {
        RuleFor(x => x.Scope)
            .IsInEnum()
            .When(x => x.Scope.HasValue);

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, MaxPageSize);
    }
}

using FluentValidation;

namespace ParkingApp.Application.BackOffice.Queries.GetWithdrawals;

public sealed class GetWithdrawalsQueryValidator : AbstractValidator<GetWithdrawalsQuery>
{
    public GetWithdrawalsQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status.HasValue);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

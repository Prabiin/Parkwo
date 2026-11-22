using FluentValidation;

namespace ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutAccount;

public sealed class UpdatePayoutAccountCommandValidator : AbstractValidator<UpdatePayoutAccountCommand>
{
    public UpdatePayoutAccountCommandValidator()
    {
        RuleFor(x => x.ProviderId).NotEmpty();

        RuleFor(x => x.PayoutAccount)
            .NotNull()
            .SetValidator(new PayoutAccountInputValidator());
    }
}

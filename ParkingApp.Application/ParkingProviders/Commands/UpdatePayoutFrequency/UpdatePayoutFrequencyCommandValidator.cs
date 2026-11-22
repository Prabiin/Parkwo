using FluentValidation;

namespace ParkingApp.Application.ParkingProviders.Commands.UpdatePayoutFrequency;

public sealed class UpdatePayoutFrequencyCommandValidator : AbstractValidator<UpdatePayoutFrequencyCommand>
{
    public UpdatePayoutFrequencyCommandValidator()
    {
        RuleFor(x => x.ProviderId).NotEmpty();
        RuleFor(x => x.PayoutFrequency).IsInEnum();
    }
}

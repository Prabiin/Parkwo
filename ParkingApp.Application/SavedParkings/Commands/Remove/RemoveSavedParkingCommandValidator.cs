using FluentValidation;

namespace ParkingApp.Application.SavedParkings.Commands.Remove;

public sealed class RemoveSavedParkingCommandValidator : AbstractValidator<RemoveSavedParkingCommand>
{
    public RemoveSavedParkingCommandValidator()
    {
        RuleFor(x => x.SavedId)
            .NotEmpty()
            .WithMessage("SavedId is required.");
    }
}

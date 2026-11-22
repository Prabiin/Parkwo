using FluentValidation;

namespace ParkingApp.Application.SavedParkings.Commands.Save;

public sealed class SaveParkingCommandValidator : AbstractValidator<SaveParkingCommand>
{
    public SaveParkingCommandValidator()
    {
        RuleFor(x => x)
            .Must(x => x.FacilityId.HasValue ^ x.FreeParkingId.HasValue)
            .WithMessage("Send exactly one of facilityId or freeParkingId.")
            .OverridePropertyName("Target");
    }
}

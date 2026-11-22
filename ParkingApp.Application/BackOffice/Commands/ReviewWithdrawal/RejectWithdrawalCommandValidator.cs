using FluentValidation;

namespace ParkingApp.Application.BackOffice.Commands.ReviewWithdrawal;

public sealed class RejectWithdrawalCommandValidator : AbstractValidator<RejectWithdrawalCommand>
{
    public RejectWithdrawalCommandValidator()
    {
        RuleFor(x => x.WithdrawalId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty()
            .MaximumLength(500)
            .WithMessage("Give the owner a reason for the rejection (max 500 characters).");
    }
}

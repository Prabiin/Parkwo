using FluentValidation;

namespace ParkingApp.Application.BackOffice.Commands.ReviewWithdrawal;

public sealed class ApproveWithdrawalCommandValidator : AbstractValidator<ApproveWithdrawalCommand>
{
    public ApproveWithdrawalCommandValidator()
    {
        RuleFor(x => x.WithdrawalId).NotEmpty();
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

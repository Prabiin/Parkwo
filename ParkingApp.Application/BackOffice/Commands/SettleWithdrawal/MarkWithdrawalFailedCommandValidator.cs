using FluentValidation;

namespace ParkingApp.Application.BackOffice.Commands.SettleWithdrawal;

public sealed class MarkWithdrawalFailedCommandValidator : AbstractValidator<MarkWithdrawalFailedCommand>
{
    public MarkWithdrawalFailedCommandValidator()
    {
        RuleFor(x => x.WithdrawalId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

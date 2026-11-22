using FluentValidation;

namespace ParkingApp.Application.BackOffice.Commands.SettleWithdrawal;

public sealed class MarkWithdrawalPaidCommandValidator : AbstractValidator<MarkWithdrawalPaidCommand>
{
    public MarkWithdrawalPaidCommandValidator()
    {
        RuleFor(x => x.WithdrawalId).NotEmpty();
        RuleFor(x => x.BankReference).MaximumLength(100);
    }
}

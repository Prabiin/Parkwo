using System.Text.RegularExpressions;
using FluentValidation;

namespace ParkingApp.Application.ParkingProviders;

public sealed class PayoutAccountInputValidator : AbstractValidator<PayoutAccountInput>
{
    public PayoutAccountInputValidator()
    {
        RuleFor(x => x.BankName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.BranchName)
            .MaximumLength(100);

        RuleFor(x => x.AccountName)
            .NotEmpty()
            .MaximumLength(150)
            .WithMessage("Account holder name is required, exactly as the bank has it.");

        // Nepali bank account numbers are 10-20 characters, mostly digits, a
        // few banks mix in letters. Spaces and dashes are tolerated on input.
        RuleFor(x => x.AccountNumber)
            .NotEmpty()
            .Must(n => n is not null && Regex.IsMatch(Normalize(n), "^[A-Z0-9]{6,30}$"))
            .WithMessage("Account number must be 6 to 30 letters or digits.");
    }

    public static string Normalize(string accountNumber)
        => accountNumber.Replace(" ", "").Replace("-", "").Trim().ToUpperInvariant();
}

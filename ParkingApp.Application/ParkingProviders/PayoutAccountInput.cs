namespace ParkingApp.Application.ParkingProviders;

/// <summary>
/// The bank account Parkwo pays a provider's earnings into. Riders always pay
/// Parkwo's merchant account; this is where the owner's share goes.
/// </summary>
public sealed record PayoutAccountInput(
    string BankName,
    string? BranchName,
    string AccountName,
    string AccountNumber);

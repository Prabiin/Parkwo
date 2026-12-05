namespace ParkingApp.Application.Common.Interfaces;

/// <summary>
/// One bank (or wallet) that can take a Fonepay Checkout payment. The rider
/// app shows these, then opens the chosen one's app:
/// <c>{IntentScheme}/?qrPayload={url-encoded payload}</c>, restricted to
/// <see cref="PackageName"/> on Android.
/// </summary>
public sealed record FonepayCheckoutBank(
    string BankName,
    string BankCode,
    string? BankIcon,
    string? PackageName,
    string IntentScheme);

/// <summary>The Fonepay Checkout bank list, fetched from Fonepay server-to-server.</summary>
public interface IFonepayCheckoutBanks
{
    Task<IReadOnlyList<FonepayCheckoutBank>> GetBanksAsync(
        string? mobileNumber,
        CancellationToken cancellationToken = default);
}

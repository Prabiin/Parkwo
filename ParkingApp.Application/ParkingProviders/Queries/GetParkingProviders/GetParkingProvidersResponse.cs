using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Queries.GetParkingProviders;

/// <param name="PayoutAccount">Null for a provider registered before payout accounts were required.</param>
public record ParkingProviderItemResponse(
    Guid Id,
    ProviderTypeEnum ProviderType,
    string ProviderTypeDescription,
    Guid? OwnerUserId,
    Guid? OwnerOrganizationId,
    PayoutAccountSummaryResponse? PayoutAccount);

/// <param name="MaskedAccountNumber">Only the last four characters are shown.</param>
/// <param name="IsVerified">False until BackOffice confirms the account; payouts wait until then.</param>
public record PayoutAccountSummaryResponse(
    string BankName,
    string? BranchName,
    string AccountName,
    string MaskedAccountNumber,
    bool IsVerified);

public record GetParkingProvidersResponse(
    IReadOnlyList<ParkingProviderItemResponse> ParkingProviders);

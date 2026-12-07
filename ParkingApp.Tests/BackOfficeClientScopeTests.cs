using ParkingApp.Application.BackOffice;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Tests;

/// <summary>
/// A client user of the BackOffice sees and manages only their own provider's
/// records; Parkwo staff see everything.
/// </summary>
public class BackOfficeClientScopeTests
{
    private static readonly Guid ProviderA = Guid.NewGuid();
    private static readonly Guid ProviderB = Guid.NewGuid();

    private static BackOfficeUserScope Staff() =>
        new(Guid.NewGuid(), BackOfficeAccountTypeEnum.ParkwoStaff, null);

    private static BackOfficeUserScope Client(Guid providerId) =>
        new(Guid.NewGuid(), BackOfficeAccountTypeEnum.ClientUser, providerId);

    [Fact]
    public void Parkwo_staff_have_no_provider_limit_and_see_every_provider()
    {
        var scope = Staff();

        Assert.False(scope.IsClient);
        Assert.Null(scope.ProviderId);
        Assert.True(scope.CanSee(ProviderA));
        Assert.True(scope.CanSee(ProviderB));
        Assert.True(scope.CanSee(null));
    }

    [Fact]
    public void A_client_is_limited_to_their_own_provider()
    {
        var scope = Client(ProviderA);

        Assert.True(scope.IsClient);
        Assert.Equal(ProviderA, scope.ProviderId);
        Assert.True(scope.CanSee(ProviderA));
        Assert.False(scope.CanSee(ProviderB));
        Assert.False(scope.CanSee(null));
    }

    [Fact]
    public void A_staff_account_with_a_stale_provider_id_is_still_unlimited()
    {
        var scope = new BackOfficeUserScope(Guid.NewGuid(), BackOfficeAccountTypeEnum.ParkwoStaff, ProviderA);

        Assert.Null(scope.ProviderId);
        Assert.True(scope.CanSee(ProviderB));
    }
}

using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Banners.Queries;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Infrastructure.Auth;

namespace ParkingApp.Api.Apis;

/// <summary>
/// Rider-facing read of the home-screen banner carousel: only banners that
/// are active and inside their schedule window right now, in display order.
/// </summary>
public class BannerApi : EndpointGroupBase
{
    public override void Map(IEndpointRouteBuilder app)
    {
        app.MapGroup("banners")
            .MapGet(GetActive, "", "")
            .RequireAuthorization(ProfileCompleteRequirement.PolicyName);
    }

    private static async Task<IResult> GetActive(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetActiveBannersQuery, GetActiveBannersResponse>(sender,
            new GetActiveBannersQuery(), serviceProvider, cancellationToken);
}

using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.BackOffice.Queries.GetDashboard;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;

namespace ParkingApp.Api.Apis.BackOffice.Dashboard;

public class BackOfficeDashboardApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice").RequireAuthorization(BackOfficePolicy);

        group.MapGet("dashboard", Dashboard)
            .RequireBackOfficePermission("Dashboard", "View");
    }

    private static async Task<IResult> Dashboard(
        ISender sender,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => await ExecuteQuery<GetDashboardQuery, GetDashboardResponse>(
            sender, new GetDashboardQuery(), serviceProvider, cancellationToken);
}

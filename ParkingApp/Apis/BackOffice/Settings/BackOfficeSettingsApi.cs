using Microsoft.AspNetCore.Mvc;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Settings;

namespace ParkingApp.Api.Apis.BackOffice.Settings;

/// <summary>
/// Settings menu: Default values (CRUD), Rate calculator (calculate only,
/// nothing saved) and Job status (read-only). Default values are stored and
/// served but not yet used by bookings, gate, payouts or uploads: those still
/// read configuration until the BackOffice screens are finished.
/// </summary>
public class BackOfficeSettingsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice/settings");

        // Default values. PUT creates or changes values; DELETE puts one back to its default.
        group.MapGet("default-values", (ISender s, IServiceProvider sp, CancellationToken ct)
                => GetPage(SystemSettingPages.DefaultValues, s, sp, ct))
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "View");
        group.MapPut("default-values", ([FromBody] UpdateSettingsRequest body, ISender s, IServiceProvider sp, CancellationToken ct)
                => Update(SystemSettingPages.DefaultValues, body, s, sp, ct))
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "Edit");
        group.MapDelete("default-values/{key}", (string key, ISender s, IServiceProvider sp, CancellationToken ct)
                => Reset(SystemSettingPages.DefaultValues, key, s, sp, ct))
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "Edit");

        // Rate calculator.
        // Rate calculator: calculate only, nothing is saved.
        group.MapPost("rate-calculator/calculate", Calculate)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("RateCalculator", "View");

        // Job status (read-only).
        group.MapGet("jobs", Jobs)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("JobStatus", "View");
    }

    private static Task<IResult> GetPage(string page, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetSettingsPageQuery, SettingsPageResponse>(sender,
            new GetSettingsPageQuery(page), serviceProvider, cancellationToken);

    private static Task<IResult> Update(string page, UpdateSettingsRequest body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteCommand<UpdateSettingsCommand, SettingsPageResponse>(sender,
            new UpdateSettingsCommand(page, body.Values), serviceProvider, cancellationToken);

    private static Task<IResult> Reset(string page, string key, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteCommand<ResetSettingCommand, SettingsPageResponse>(sender,
            new ResetSettingCommand(page, key), serviceProvider, cancellationToken);

    private static Task<IResult> Calculate([FromBody] CalculateRateQuery body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteQuery<CalculateRateQuery, RateCalculationResponse>(sender, body, serviceProvider, cancellationToken);

    private static Task<IResult> Jobs(ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteQuery<GetJobStatusesQuery, IReadOnlyList<JobStatusDto>>(sender,
            new GetJobStatusesQuery(), serviceProvider, cancellationToken);
}

public sealed class UpdateSettingsRequest
{
    /// <summary>Settings to save: [{ "key": "Payout.MinimumWithdrawalNpr", "value": "1000" }].</summary>
    public List<SettingValueInput>? Values { get; set; }
}

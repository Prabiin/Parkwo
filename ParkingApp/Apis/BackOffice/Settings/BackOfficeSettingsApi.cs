using Microsoft.AspNetCore.Mvc;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Settings;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Api.Apis.BackOffice.Settings;

/// <summary>
/// Settings menu: Parking charge rules (CRUD + quote), Rate calculator (init +
/// calculate, nothing saved), Default values (CRUD) and Job status (read-only).
/// Preview: charge rules and default values are stored and served but not yet
/// used by bookings, gate, payouts or uploads; those still read configuration
/// until the BackOffice screens are finished. Handlers are named methods, not
/// lambdas, so Swagger lists every route under this group.
/// </summary>
public class BackOfficeSettingsApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice/settings");

        // Parking charge rules.
        group.MapGet("parking-charge-rules/init", ChargeRuleInit)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "List");
        group.MapGet("parking-charge-rules/facilities", ChargeRuleFacilities)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "List");
        group.MapGet("parking-charge-rules", ChargeRules)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "List");
        group.MapGet("parking-charge-rules/{id:guid}", ChargeRule)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "View");
        group.MapPost("parking-charge-rules", CreateChargeRule)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "Add");
        group.MapPut("parking-charge-rules/{id:guid}", UpdateChargeRule)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "Edit");
        group.MapDelete("parking-charge-rules/{id:guid}", DeleteChargeRule)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "Delete");
        group.MapPost("parking-charge-rules/quote", QuoteChargeRule)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("ParkingChargeRules", "View");

        // Rate calculator: options and calculate only, nothing is saved.
        group.MapGet("rate-calculator/init", RateCalculatorInit)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("RateCalculator", "View");
        group.MapPost("rate-calculator/calculate", Calculate)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("RateCalculator", "View");

        // Default values. PUT creates or changes values; DELETE puts one back to its default.
        group.MapGet("default-values", DefaultValues)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "View");
        group.MapPut("default-values", UpdateDefaultValues)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "Edit");
        group.MapDelete("default-values/{key}", ResetDefaultValue)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("DefaultValues", "Edit");

        // Job status (read-only).
        group.MapGet("jobs", Jobs)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("JobStatus", "View");
    }

    // ---- Parking charge rules ----

    private static Task<IResult> ChargeRuleInit(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetParkingChargeRuleInitQuery, ParkingChargeRuleInitResponse>(sender,
            new GetParkingChargeRuleInitQuery(), serviceProvider, cancellationToken);

    private static Task<IResult> ChargeRuleFacilities(string? search, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetChargeRuleFacilityOptionsQuery, IReadOnlyList<ChargeRuleFacilityOption>>(sender,
            new GetChargeRuleFacilityOptionsQuery(search), serviceProvider, cancellationToken);

    private static Task<IResult> ChargeRules(Guid? facilityId, VehicleTypeEnum? vehicleType, bool? isActive,
        string? search, int? page, int? pageSize, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetParkingChargeRulesQuery, GetParkingChargeRulesResponse>(sender,
            new GetParkingChargeRulesQuery(facilityId, vehicleType, isActive, search, page ?? 1, pageSize ?? 20),
            serviceProvider, cancellationToken);

    private static Task<IResult> ChargeRule(Guid id, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetParkingChargeRuleByIdQuery, ParkingChargeRuleResponse>(sender,
            new GetParkingChargeRuleByIdQuery(id), serviceProvider, cancellationToken);

    private static Task<IResult> CreateChargeRule([FromBody] ParkingChargeRuleRequest body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteCommand<SaveParkingChargeRuleCommand, ParkingChargeRuleResponse>(sender,
            body.ToCommand(null), serviceProvider, cancellationToken);

    private static Task<IResult> UpdateChargeRule(Guid id, [FromBody] ParkingChargeRuleRequest body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteCommand<SaveParkingChargeRuleCommand, ParkingChargeRuleResponse>(sender,
            body.ToCommand(id), serviceProvider, cancellationToken);

    private static Task<IResult> DeleteChargeRule(Guid id, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteCommand<DeleteParkingChargeRuleCommand, Guid>(sender,
            new DeleteParkingChargeRuleCommand(id), serviceProvider, cancellationToken);

    private static Task<IResult> QuoteChargeRule([FromBody] QuoteParkingChargeQuery body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteQuery<QuoteParkingChargeQuery, ChargeQuoteResponse>(sender, body, serviceProvider, cancellationToken);

    // ---- Rate calculator ----

    private static Task<IResult> RateCalculatorInit(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetRateCalculatorInitQuery, RateCalculatorInitResponse>(sender,
            new GetRateCalculatorInitQuery(), serviceProvider, cancellationToken);

    private static Task<IResult> Calculate([FromBody] CalculateRateQuery body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteQuery<CalculateRateQuery, RateCalculationResponse>(sender, body, serviceProvider, cancellationToken);

    // ---- Default values ----

    private static Task<IResult> DefaultValues(ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteQuery<GetSettingsPageQuery, SettingsPageResponse>(sender,
            new GetSettingsPageQuery(SystemSettingPages.DefaultValues), serviceProvider, cancellationToken);

    private static Task<IResult> UpdateDefaultValues([FromBody] UpdateSettingsRequest body, ISender sender,
        IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteCommand<UpdateSettingsCommand, SettingsPageResponse>(sender,
            new UpdateSettingsCommand(SystemSettingPages.DefaultValues, body.Values), serviceProvider, cancellationToken);

    private static Task<IResult> ResetDefaultValue(string key, ISender sender, IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
        => ExecuteCommand<ResetSettingCommand, SettingsPageResponse>(sender,
            new ResetSettingCommand(SystemSettingPages.DefaultValues, key), serviceProvider, cancellationToken);

    // ---- Job status ----

    private static Task<IResult> Jobs(ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => ExecuteQuery<GetJobStatusesQuery, IReadOnlyList<JobStatusDto>>(sender,
            new GetJobStatusesQuery(), serviceProvider, cancellationToken);
}

public sealed class UpdateSettingsRequest
{
    /// <summary>Settings to save: [{ "key": "Payout.MinimumWithdrawalNpr", "value": "1000" }].</summary>
    public List<SettingValueInput>? Values { get; set; }
}

public sealed class ParkingChargeRuleRequest
{
    public Guid FacilityId { get; set; }

    /// <summary>1 = two wheeler, 2 = four wheeler (see init).</summary>
    public VehicleTypeEnum VehicleType { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>[{ "upToMinutes": 30, "priceNpr": 50 }, { "upToMinutes": 60, "priceNpr": 80 }].</summary>
    public List<ChargeSlabDto>? Slabs { get; set; }

    /// <summary>After the last slab, every this many started minutes adds <see cref="ExtraPriceNpr"/>. Null for none.</summary>
    public int? ExtraEveryMinutes { get; set; }

    public decimal? ExtraPriceNpr { get; set; }

    public SaveParkingChargeRuleCommand ToCommand(Guid? id)
        => new(id, FacilityId, VehicleType, IsActive, Slabs, ExtraEveryMinutes, ExtraPriceNpr);
}

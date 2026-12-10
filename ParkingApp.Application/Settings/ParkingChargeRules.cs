using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Common.Models;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.Settings;

// Parking charge rules: per facility and vehicle type, what a stay costs by
// its length. Preview: stored and priced here, but bookings, walk-ins and the
// gate still charge the flat per-hour rate until the switch-over.

public sealed record ChargeSlabDto(int UpToMinutes, decimal PriceNpr);

/// <summary>The pricing part of a rule, shared by save and quote.</summary>
public interface IChargeRuleBody
{
    IReadOnlyList<ChargeSlabDto>? Slabs { get; }
    int? ExtraEveryMinutes { get; }
    decimal? ExtraPriceNpr { get; }
}

/// <summary>Turns a length of stay into a price under a rule.</summary>
public static class ParkingChargeCalculator
{
    /// <summary>
    /// The first slab the stay fits in (up to and including its minutes). Past
    /// the last slab: the last slab's price plus the extra price for every
    /// started extra block; with no extra charge set, the last slab is the cap.
    /// Any stay, however short, costs at least the first slab.
    /// </summary>
    public static decimal Price(IReadOnlyList<ChargeSlabDto> slabs, int? extraEveryMinutes, decimal? extraPriceNpr, int minutes)
    {
        var ordered = slabs.OrderBy(s => s.UpToMinutes).ToList();
        var stay = Math.Max(1, minutes);

        foreach (var slab in ordered)
            if (stay <= slab.UpToMinutes)
                return slab.PriceNpr;

        var last = ordered[^1];
        if (extraEveryMinutes is not > 0 || extraPriceNpr is null)
            return last.PriceNpr;

        var blocks = (int)Math.Ceiling((stay - last.UpToMinutes) / (double)extraEveryMinutes.Value);
        return last.PriceNpr + blocks * extraPriceNpr.Value;
    }

    /// <summary>"Up to 30 min: NPR 50 · Up to 1 h: NPR 80 · then NPR 50 per started 1 h".</summary>
    public static string Describe(IReadOnlyList<ChargeSlabDto> slabs, int? extraEveryMinutes, decimal? extraPriceNpr)
    {
        var parts = slabs.OrderBy(s => s.UpToMinutes)
            .Select(s => $"Up to {Duration(s.UpToMinutes)}: NPR {s.PriceNpr:0.##}")
            .ToList();

        parts.Add(extraEveryMinutes is > 0 && extraPriceNpr is not null
            ? $"then NPR {extraPriceNpr:0.##} per started {Duration(extraEveryMinutes.Value)}"
            : "no extra charge after that");

        return string.Join(" · ", parts);
    }

    public static string Duration(int minutes)
    {
        var h = minutes / 60;
        var m = minutes % 60;
        return (h, m) switch
        {
            (0, _) => $"{m} min",
            (_, 0) => $"{h} h",
            _ => $"{h} h {m} min"
        };
    }
}

internal static class ChargeRuleValidation
{
    public const int MaxSlabs = 20;
    public const int MaxMinutes = 7 * 24 * 60;

    public static void AddBodyRules<T>(AbstractValidator<T> v) where T : IChargeRuleBody
    {
        v.RuleFor(x => x.Slabs)
            .NotEmpty().WithMessage("Add at least one price slab.")
            .Must(s => s!.Count <= MaxSlabs).WithMessage($"A rule can have at most {MaxSlabs} slabs.");

        v.RuleForEach(x => x.Slabs).ChildRules(slab =>
        {
            slab.RuleFor(s => s.UpToMinutes).InclusiveBetween(1, MaxMinutes)
                .WithMessage($"Each slab's minutes must be between 1 and {MaxMinutes}.");
            slab.RuleFor(s => s.PriceNpr).InclusiveBetween(0, 100_000)
                .WithMessage("Each slab's price must be between 0 and 100,000.");
            slab.RuleFor(s => s.PriceNpr).Must(p => decimal.Round(p, 2) == p)
                .WithMessage("Prices can have at most 2 decimal places.");
        });

        v.RuleFor(x => x.Slabs)
            .Must(s => s!.Select(x => x.UpToMinutes).Distinct().Count() == s!.Count)
            .WithMessage("Two slabs cannot end at the same minute.")
            .Must(s => s!.OrderBy(x => x.UpToMinutes).Zip(s!.OrderBy(x => x.UpToMinutes).Skip(1))
                .All(p => p.Second.PriceNpr >= p.First.PriceNpr))
            .WithMessage("A longer stay cannot cost less than a shorter one.")
            .When(x => x.Slabs is { Count: > 0 });

        v.RuleFor(x => x.ExtraPriceNpr)
            .NotNull().WithMessage("Set the extra price too, or leave both extra fields empty.")
            .When(x => x.ExtraEveryMinutes is not null);
        v.RuleFor(x => x.ExtraEveryMinutes)
            .NotNull().WithMessage("Set how often the extra price repeats too, or leave both extra fields empty.")
            .When(x => x.ExtraPriceNpr is not null);
        v.RuleFor(x => x.ExtraEveryMinutes).InclusiveBetween(1, 24 * 60)
            .When(x => x.ExtraEveryMinutes is not null);
        v.RuleFor(x => x.ExtraPriceNpr).InclusiveBetween(0, 100_000)
            .When(x => x.ExtraPriceNpr is not null);
    }
}

// ---- Init and facility picker ----

public sealed record ChargeRulePreset(string Name, VehicleTypeEnum VehicleType, IReadOnlyList<ChargeSlabDto> Slabs,
    int? ExtraEveryMinutes, decimal? ExtraPriceNpr, string Description);

public sealed record ParkingChargeRuleInitResponse(
    IReadOnlyList<ListModel<VehicleTypeEnum>> VehicleTypes,
    IReadOnlyList<ChargeRulePreset> Presets,
    bool AppliesToOperations,
    string? Note);

public sealed record GetParkingChargeRuleInitQuery : IRequestResult<GetParkingChargeRuleInitQuery, ParkingChargeRuleInitResponse>;

public sealed class GetParkingChargeRuleInitQueryHandler
    : IRequestResultHandler<GetParkingChargeRuleInitQuery, ParkingChargeRuleInitResponse>
{
    public const string NotInUseNote =
        "Preview: rules are saved but bookings, walk-ins and the gate still charge the flat per-hour price. "
        + "They take effect once the switch-over is released.";

    private static readonly ChargeRulePreset[] Presets =
    [
        Preset("Typical four-wheeler", VehicleTypeEnum.FourWheeler, [new(30, 50), new(60, 80), new(90, 120), new(120, 150)], 60, 50),
        Preset("Typical two-wheeler", VehicleTypeEnum.TwoWheeler, [new(30, 15), new(60, 25), new(90, 40), new(120, 50)], 60, 20)
    ];

    public Task<Result<ParkingChargeRuleInitResponse>> Handle(
        GetParkingChargeRuleInitQuery request,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Result<ParkingChargeRuleInitResponse>.Success(new ParkingChargeRuleInitResponse(
            ListModel<VehicleTypeEnum>.FromEnum(), Presets, false, NotInUseNote)));

    private static ChargeRulePreset Preset(string name, VehicleTypeEnum type, ChargeSlabDto[] slabs, int every, decimal price)
        => new(name, type, slabs, every, price, ParkingChargeCalculator.Describe(slabs, every, price));
}

public sealed record ChargeRuleFacilityOption(Guid Id, string Name, string Address, bool HasTwoWheelerRule, bool HasFourWheelerRule);

/// <summary>Facilities to pick from (the caller's own provider's only, for client users).</summary>
public sealed record GetChargeRuleFacilityOptionsQuery(string? Search)
    : IRequestResult<GetChargeRuleFacilityOptionsQuery, IReadOnlyList<ChargeRuleFacilityOption>>;

public sealed class GetChargeRuleFacilityOptionsQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetChargeRuleFacilityOptionsQuery, IReadOnlyList<ChargeRuleFacilityOption>>
{
    public async Task<Result<IReadOnlyList<ChargeRuleFacilityOption>>> Handle(
        GetChargeRuleFacilityOptionsQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<IReadOnlyList<ChargeRuleFacilityOption>>();
        var providerId = scope.Value!.ProviderId;

        var query = context.ParkingFacilities.AsNoTracking()
            .Where(f => providerId == null || f.ProviderId == providerId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(f => f.Name.ToLower().Contains(term) || f.Address.ToLower().Contains(term));
        }

        var options = await query
            .OrderBy(f => f.Name)
            .Take(50)
            .Select(f => new ChargeRuleFacilityOption(
                f.Id, f.Name, f.Address,
                context.ParkingChargeRules.Any(r => r.FacilityId == f.Id && r.VehicleType == VehicleTypeEnum.TwoWheeler),
                context.ParkingChargeRules.Any(r => r.FacilityId == f.Id && r.VehicleType == VehicleTypeEnum.FourWheeler)))
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<ChargeRuleFacilityOption>>.Success(options);
    }
}

// ---- Read ----

public sealed record ParkingChargeRuleResponse(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    VehicleTypeEnum VehicleType,
    string VehicleTypeText,
    bool IsActive,
    IReadOnlyList<ChargeSlabDto> Slabs,
    int? ExtraEveryMinutes,
    decimal? ExtraPriceNpr,
    string Description,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

public sealed record GetParkingChargeRulesResponse(
    IReadOnlyList<ParkingChargeRuleResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    bool AppliesToOperations,
    string? Note);

public sealed record GetParkingChargeRulesQuery(
    Guid? FacilityId,
    VehicleTypeEnum? VehicleType,
    bool? IsActive,
    string? Search,
    int Page = 1,
    int PageSize = 20)
    : IRequestResult<GetParkingChargeRulesQuery, GetParkingChargeRulesResponse>;

public sealed class GetParkingChargeRulesQueryValidator : AbstractValidator<GetParkingChargeRulesQuery>
{
    public GetParkingChargeRulesQueryValidator()
    {
        RuleFor(x => x.VehicleType).IsInEnum().When(x => x.VehicleType.HasValue);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class GetParkingChargeRulesQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetParkingChargeRulesQuery, GetParkingChargeRulesResponse>
{
    public async Task<Result<GetParkingChargeRulesResponse>> Handle(
        GetParkingChargeRulesQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<GetParkingChargeRulesResponse>();
        var providerId = scope.Value!.ProviderId;

        var query = context.ParkingChargeRules.AsNoTracking()
            .Where(r => providerId == null || r.Facility!.ProviderId == providerId);

        if (request.FacilityId is { } facilityId) query = query.Where(r => r.FacilityId == facilityId);
        if (request.VehicleType is { } type) query = query.Where(r => r.VehicleType == type);
        if (request.IsActive is { } active) query = query.Where(r => r.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            query = query.Where(r => r.Facility!.Name.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var rules = await query
            .Include(r => r.Facility)
            .Include(r => r.Slabs)
            .OrderBy(r => r.Facility!.Name).ThenBy(r => r.VehicleType)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result<GetParkingChargeRulesResponse>.Success(new GetParkingChargeRulesResponse(
            rules.Select(ChargeRuleMapping.ToResponse).ToList(), request.Page, request.PageSize, total,
            false, GetParkingChargeRuleInitQueryHandler.NotInUseNote));
    }
}

public sealed record GetParkingChargeRuleByIdQuery(Guid Id)
    : IRequestResult<GetParkingChargeRuleByIdQuery, ParkingChargeRuleResponse>;

public sealed class GetParkingChargeRuleByIdQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetParkingChargeRuleByIdQuery, ParkingChargeRuleResponse>
{
    public async Task<Result<ParkingChargeRuleResponse>> Handle(
        GetParkingChargeRuleByIdQuery request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<ParkingChargeRuleResponse>();

        var rule = await context.ParkingChargeRules.AsNoTracking()
            .Include(r => r.Facility)
            .Include(r => r.Slabs)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        return rule is null || !scope.Value!.CanSee(rule.Facility!.ProviderId)
            ? Result<ParkingChargeRuleResponse>.Failure("Parking charge rule not found.", 404)
            : Result<ParkingChargeRuleResponse>.Success(ChargeRuleMapping.ToResponse(rule));
    }
}

// ---- Create / update / delete ----

public sealed record SaveParkingChargeRuleCommand(
    Guid? Id,
    Guid FacilityId,
    VehicleTypeEnum VehicleType,
    bool IsActive,
    IReadOnlyList<ChargeSlabDto>? Slabs,
    int? ExtraEveryMinutes,
    decimal? ExtraPriceNpr)
    : IRequestResult<SaveParkingChargeRuleCommand, ParkingChargeRuleResponse>, IChargeRuleBody;

public sealed class SaveParkingChargeRuleCommandValidator : AbstractValidator<SaveParkingChargeRuleCommand>
{
    public SaveParkingChargeRuleCommandValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.VehicleType).IsInEnum();
        ChargeRuleValidation.AddBodyRules(this);
    }
}

/// <summary>Creates a rule (no <see cref="SaveParkingChargeRuleCommand.Id"/>) or replaces one.</summary>
public sealed class SaveParkingChargeRuleCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<SaveParkingChargeRuleCommand, ParkingChargeRuleResponse>
{
    public async Task<Result<ParkingChargeRuleResponse>> Handle(
        SaveParkingChargeRuleCommand request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<ParkingChargeRuleResponse>();

        var facility = await context.ParkingFacilities.AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == request.FacilityId, cancellationToken);
        if (facility is null || !scope.Value!.CanSee(facility.ProviderId))
            return Result<ParkingChargeRuleResponse>.Failure("Parking facility not found.", 404);

        ParkingChargeRule? rule = null;
        if (request.Id is { } id)
        {
            rule = await context.ParkingChargeRules
                .Include(r => r.Facility)
                .Include(r => r.Slabs)
                .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
            if (rule is null || !scope.Value!.CanSee(rule.Facility!.ProviderId))
                return Result<ParkingChargeRuleResponse>.Failure("Parking charge rule not found.", 404);
        }

        var duplicate = await context.ParkingChargeRules.AnyAsync(r =>
            r.FacilityId == request.FacilityId && r.VehicleType == request.VehicleType && r.Id != request.Id,
            cancellationToken);
        if (duplicate)
            return Result<ParkingChargeRuleResponse>.Failure(
                "This facility already has a rule for that vehicle type. Edit that rule instead.", 409);

        var now = DateTimeOffset.UtcNow;
        var isNew = rule is null;
        if (rule is null)
        {
            rule = new ParkingChargeRule { CreatedAtUtc = now, CreatedBy = currentUser.UserId };
            context.ParkingChargeRules.Add(rule);
        }
        else
        {
            context.ParkingChargeSlabs.RemoveRange(rule.Slabs);
            rule.Slabs.Clear();
            rule.UpdatedAtUtc = now;
            rule.UpdatedBy = currentUser.UserId;
        }

        rule.FacilityId = request.FacilityId;
        rule.VehicleType = request.VehicleType;
        rule.IsActive = request.IsActive;
        rule.ExtraEveryMinutes = request.ExtraEveryMinutes;
        rule.ExtraPriceNpr = request.ExtraPriceNpr;
        foreach (var slab in request.Slabs!.OrderBy(s => s.UpToMinutes))
            rule.Slabs.Add(new ParkingChargeSlab { RuleId = rule.Id, UpToMinutes = slab.UpToMinutes, PriceNpr = slab.PriceNpr });

        var description = ParkingChargeCalculator.Describe(request.Slabs!, request.ExtraEveryMinutes, request.ExtraPriceNpr);
        await audit.RecordAsync(isNew ? "Create" : "Update", nameof(ParkingChargeRule), rule.Id,
            $"{(isNew ? "Created" : "Updated")} {request.VehicleType.ToDescription().ToLowerInvariant()} charge rule for "
            + $"\"{facility.Name}\"{(request.IsActive ? "" : " (inactive)")}: {description}", cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        rule.Facility = facility;
        return Result<ParkingChargeRuleResponse>.Success(ChargeRuleMapping.ToResponse(rule));
    }
}

public sealed record DeleteParkingChargeRuleCommand(Guid Id) : IRequestResult<DeleteParkingChargeRuleCommand, Guid>;

public sealed class DeleteParkingChargeRuleCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter audit)
    : IRequestResultHandler<DeleteParkingChargeRuleCommand, Guid>
{
    public async Task<Result<Guid>> Handle(DeleteParkingChargeRuleCommand request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Guid>();

        var rule = await context.ParkingChargeRules
            .Include(r => r.Facility)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);
        if (rule is null || !scope.Value!.CanSee(rule.Facility!.ProviderId))
            return Result<Guid>.Failure("Parking charge rule not found.", 404);

        context.ParkingChargeRules.Remove(rule);
        await audit.RecordAsync("Delete", nameof(ParkingChargeRule), rule.Id,
            $"Deleted {rule.VehicleType.ToDescription().ToLowerInvariant()} charge rule for \"{rule.Facility!.Name}\".",
            cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(rule.Id);
    }
}

// ---- Quote (preview a rule, saved or not) ----

public sealed record ChargeQuoteRow(int Minutes, string Duration, decimal PriceNpr);

public sealed record ChargeQuoteResponse(
    string Description,
    decimal? PriceNpr,
    IReadOnlyList<ChargeQuoteRow> Table);

/// <summary>
/// Prices a rule without saving it, so the screen can show "what a rider pays"
/// while the rule is being edited. <see cref="DurationMinutes"/> prices one
/// stay; the table lists every <see cref="StepMinutes"/> up to <see cref="UpToMinutes"/>.
/// </summary>
public sealed record QuoteParkingChargeQuery(
    IReadOnlyList<ChargeSlabDto>? Slabs,
    int? ExtraEveryMinutes,
    decimal? ExtraPriceNpr,
    int? DurationMinutes = null,
    int StepMinutes = 15,
    int UpToMinutes = 360)
    : IRequestResult<QuoteParkingChargeQuery, ChargeQuoteResponse>, IChargeRuleBody;

public sealed class QuoteParkingChargeQueryValidator : AbstractValidator<QuoteParkingChargeQuery>
{
    public QuoteParkingChargeQueryValidator()
    {
        ChargeRuleValidation.AddBodyRules(this);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(1, ChargeRuleValidation.MaxMinutes).When(x => x.DurationMinutes is not null);
        RuleFor(x => x.StepMinutes).InclusiveBetween(1, 1440);
        RuleFor(x => x.UpToMinutes).InclusiveBetween(1, ChargeRuleValidation.MaxMinutes);
        RuleFor(x => x).Must(x => x.UpToMinutes / x.StepMinutes <= 200)
            .WithMessage("The table can have at most 200 rows; use a bigger step.");
    }
}

public sealed class QuoteParkingChargeQueryHandler : IRequestResultHandler<QuoteParkingChargeQuery, ChargeQuoteResponse>
{
    public Task<Result<ChargeQuoteResponse>> Handle(QuoteParkingChargeQuery q, CancellationToken cancellationToken = default)
    {
        var slabs = q.Slabs!;
        var table = Enumerable.Range(1, q.UpToMinutes / q.StepMinutes)
            .Select(i => i * q.StepMinutes)
            .Select(m => new ChargeQuoteRow(m, ParkingChargeCalculator.Duration(m),
                ParkingChargeCalculator.Price(slabs, q.ExtraEveryMinutes, q.ExtraPriceNpr, m)))
            .ToList();

        return Task.FromResult(Result<ChargeQuoteResponse>.Success(new ChargeQuoteResponse(
            ParkingChargeCalculator.Describe(slabs, q.ExtraEveryMinutes, q.ExtraPriceNpr),
            q.DurationMinutes is { } d ? ParkingChargeCalculator.Price(slabs, q.ExtraEveryMinutes, q.ExtraPriceNpr, d) : null,
            table)));
    }
}

internal static class ChargeRuleMapping
{
    public static ParkingChargeRuleResponse ToResponse(ParkingChargeRule r)
    {
        var slabs = r.Slabs.OrderBy(s => s.UpToMinutes).Select(s => new ChargeSlabDto(s.UpToMinutes, s.PriceNpr)).ToList();
        return new ParkingChargeRuleResponse(
            r.Id, r.FacilityId, r.Facility?.Name ?? "", r.VehicleType, r.VehicleType.ToDescription(), r.IsActive,
            slabs, r.ExtraEveryMinutes, r.ExtraPriceNpr,
            ParkingChargeCalculator.Describe(slabs, r.ExtraEveryMinutes, r.ExtraPriceNpr),
            r.CreatedAtUtc, r.UpdatedAtUtc);
    }
}

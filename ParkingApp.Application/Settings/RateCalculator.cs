using System.ComponentModel;
using FluentValidation;
using ParkingApp.Application.Common.Models;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;

namespace ParkingApp.Application.Settings;

/// <summary>Which amount the calculator is given; it works out the rest.</summary>
public enum RateKnownAmount
{
    /// <summary>The price the owner sets, which is what the rider pays.</summary>
    [Description("Owner's set price (what the rider pays)")]
    OwnerPrice = 1,

    /// <summary>What the owner should end up with.</summary>
    [Description("What the owner receives")]
    OwnerReceives = 2,

    /// <summary>What Parkwo should end up with.</summary>
    [Description("What Parkwo receives")]
    ParkwoReceives = 3
}

/// <summary>What the tax percentage is charged on.</summary>
public enum RateTaxBase
{
    /// <summary>On the whole price; comes out of the owner's share.</summary>
    [Description("Whole price (paid from the owner's share)")]
    Price = 1,

    /// <summary>On Parkwo's cut only; comes out of Parkwo's share.</summary>
    [Description("Parkwo's cut only (paid from Parkwo's share)")]
    ParkwoCut = 2
}

/// <summary>Who absorbs the payment gateway's percentage.</summary>
public enum RateGatewayPaidBy
{
    [Description("Owner")]
    Owner = 1,
    [Description("Parkwo")]
    Parkwo = 2
}

/// <summary>
/// Splits one parking price between the owner, Parkwo, the payment gateway and
/// tax. Every share is a straight line in the price, so the calculator can
/// start from any one amount (the price, the owner's share or Parkwo's share)
/// and work out the others. Nothing is saved.
/// </summary>
public sealed record CalculateRateQuery(
    RateKnownAmount Known,
    decimal Amount,
    decimal GatewayPercent,
    decimal TaxPercent,
    RateTaxBase TaxBase = RateTaxBase.Price,
    RateGatewayPaidBy GatewayPaidBy = RateGatewayPaidBy.Owner,
    decimal ParkwoPercent = 0,
    decimal? ParkwoFlatFeeNpr = null)
    : IRequestResult<CalculateRateQuery, RateCalculationResponse>;

/// <summary>Every amount for one price.</summary>
public sealed record RateBreakdown(
    decimal OwnerPriceNpr,
    decimal GatewayFeeNpr,
    decimal TaxNpr,
    decimal ParkwoCutNpr,
    decimal ParkwoReceivesNpr,
    decimal OwnerReceivesNpr);

/// <summary>Each share as a percentage of the price.</summary>
public sealed record RateShares(
    decimal GatewayPercent,
    decimal TaxPercent,
    decimal ParkwoPercent,
    decimal OwnerPercent);

/// <summary>How much each share moves when the price goes up by NPR 1.</summary>
public sealed record RatePerRupee(
    decimal GatewayFeeNpr,
    decimal TaxNpr,
    decimal ParkwoReceivesNpr,
    decimal OwnerReceivesNpr);

/// <summary>Lowest prices at which each side gets more than nothing (null: never, or always).</summary>
public sealed record RateBreakEven(decimal? OwnerStartsEarningAtNpr, decimal? ParkwoStartsEarningAtNpr);

public sealed record RateCalculationResponse(
    RateBreakdown Result,
    RateShares Shares,
    RatePerRupee PerRupeeOfPrice,
    RateBreakEven BreakEven,
    decimal ParkwoFlatFeeNpr,
    IReadOnlyList<string> Formulas,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<RateBreakdown> Chart);

public sealed class CalculateRateQueryValidator : AbstractValidator<CalculateRateQuery>
{
    public CalculateRateQueryValidator()
    {
        RuleFor(x => x.Known).IsInEnum()
            .WithMessage("known must be 1 (owner's set price), 2 (what the owner receives) or 3 (what Parkwo receives).");
        RuleFor(x => x.TaxBase).IsInEnum()
            .WithMessage("taxBase must be 1 (whole price) or 2 (Parkwo's cut only).");
        RuleFor(x => x.GatewayPaidBy).IsInEnum()
            .WithMessage("gatewayPaidBy must be 1 (owner) or 2 (Parkwo).");
        RuleFor(x => x.Amount).InclusiveBetween(0, 10_000_000);
        RuleFor(x => x.GatewayPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.TaxPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.ParkwoPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.ParkwoFlatFeeNpr)
            .Must(fee => fee is null or >= 0 and <= 1_000_000)
            .WithMessage("Parkwo flat fee must be between 0 and 1,000,000.");
    }
}

public sealed class CalculateRateQueryHandler(SystemSettingsSnapshot settings)
    : IRequestResultHandler<CalculateRateQuery, RateCalculationResponse>
{
    private const int ChartPoints = 21;

    public Task<Result<RateCalculationResponse>> Handle(
        CalculateRateQuery request,
        CancellationToken cancellationToken = default)
        => Task.FromResult(RateMath.Calculate(request, request.ParkwoFlatFeeNpr ?? settings.PlatformFlatFeeNpr, ChartPoints));
}

public static class RateMath
{
    private readonly record struct Exact(decimal Price, decimal Gateway, decimal Tax, decimal ParkwoCut, decimal Parkwo, decimal Owner);

    public static Result<RateCalculationResponse> Calculate(CalculateRateQuery q, decimal flatFee, int chartPoints = 21)
    {
        var rates = new Rates(q, flatFee);

        // Shares are straight lines in the price: share(p) = slope * p + base.
        var zero = rates.Split(0);
        var one = rates.Split(1);
        var ownerSlope = one.Owner - zero.Owner;
        var parkwoSlope = one.Parkwo - zero.Parkwo;

        decimal price;
        switch (q.Known)
        {
            case RateKnownAmount.OwnerPrice:
                price = q.Amount;
                break;

            case RateKnownAmount.OwnerReceives:
                if (ownerSlope <= 0)
                    return Fail("With these rates the owner gets nothing from a higher price, so no price gives that amount.");
                price = (q.Amount - zero.Owner) / ownerSlope;
                break;

            default:
                if (parkwoSlope <= 0)
                {
                    if (parkwoSlope == 0 && zero.Parkwo == q.Amount)
                        return Fail("Parkwo gets the same amount at every price with these rates; start from the price instead.");
                    return Fail("With these rates Parkwo gets nothing from a higher price, so no price gives that amount. Add a Parkwo percentage.");
                }
                price = (q.Amount - zero.Parkwo) / parkwoSlope;
                break;
        }

        if (price < 0)
            return Fail("No price gives that amount: it is less than the fixed fee alone.");

        var exact = rates.Split(price);
        var warnings = new List<string>();
        if (exact.Owner < 0)
            warnings.Add("At this price the owner would lose money: the fees are more than the price.");
        if (exact.Parkwo < 0)
            warnings.Add("At this price Parkwo would lose money: the gateway fee or tax is more than Parkwo's cut.");
        if (q.Known != RateKnownAmount.OwnerPrice && decimal.Round(price, 2) != price)
            warnings.Add("The exact price has more than two decimals; amounts are rounded to the paisa.");

        var shares = price == 0
            ? new RateShares(0, 0, 0, 0)
            : new RateShares(Pct(exact.Gateway, price), Pct(exact.Tax, price), Pct(exact.Parkwo, price), Pct(exact.Owner, price));

        var perRupee = new RatePerRupee(
            R(one.Gateway - zero.Gateway, 4), R(one.Tax - zero.Tax, 4), R(parkwoSlope, 4), R(ownerSlope, 4));

        var breakEven = new RateBreakEven(
            ownerSlope > 0 ? R(Math.Max(0, -zero.Owner / ownerSlope)) : null,
            parkwoSlope > 0 ? R(Math.Max(0, -zero.Parkwo / parkwoSlope)) : null);

        // Chart: from free to twice this price (at least NPR 100), so the
        // screen can plot how every share grows with the price.
        var top = Math.Max(100m, decimal.Ceiling(price * 2));
        var chart = Enumerable.Range(0, chartPoints)
            .Select(i => ToBreakdown(rates.Split(top * i / (chartPoints - 1))))
            .ToList();

        return Result<RateCalculationResponse>.Success(new RateCalculationResponse(
            ToBreakdown(exact), shares, perRupee, breakEven, flatFee, rates.Formulas(), warnings, chart));
    }

    private static Result<RateCalculationResponse> Fail(string message)
        => Result<RateCalculationResponse>.Failure(message, 422);

    private static RateBreakdown ToBreakdown(Exact e)
        => new(R(e.Price), R(e.Gateway), R(e.Tax), R(e.ParkwoCut), R(e.Parkwo), R(e.Owner));

    private static decimal Pct(decimal part, decimal whole) => R(part / whole * 100m);

    private static decimal R(decimal value, int decimals = 2) => decimal.Round(value, decimals, MidpointRounding.AwayFromZero);

    private sealed class Rates(CalculateRateQuery q, decimal flatFee)
    {
        private readonly decimal _gateway = q.GatewayPercent / 100m;
        private readonly decimal _tax = q.TaxPercent / 100m;
        private readonly decimal _parkwo = q.ParkwoPercent / 100m;

        public Exact Split(decimal price)
        {
            var gateway = price * _gateway;
            var parkwoCut = flatFee + price * _parkwo;
            var tax = q.TaxBase == RateTaxBase.Price ? price * _tax : parkwoCut * _tax;

            var owner = price - parkwoCut
                        - (q.GatewayPaidBy == RateGatewayPaidBy.Owner ? gateway : 0)
                        - (q.TaxBase == RateTaxBase.Price ? tax : 0);
            var parkwo = parkwoCut
                         - (q.GatewayPaidBy == RateGatewayPaidBy.Parkwo ? gateway : 0)
                         - (q.TaxBase == RateTaxBase.ParkwoCut ? tax : 0);

            return new Exact(price, gateway, tax, parkwoCut, parkwo, owner);
        }

        public IReadOnlyList<string> Formulas()
        {
            var taxLine = q.TaxBase == RateTaxBase.Price
                ? $"Tax = price × {q.TaxPercent}% (from the owner's share)"
                : $"Tax = Parkwo's cut × {q.TaxPercent}% (from Parkwo's share)";
            var gatewayFrom = q.GatewayPaidBy == RateGatewayPaidBy.Owner ? "owner's" : "Parkwo's";

            return
            [
                $"Gateway fee = price × {q.GatewayPercent}% (from the {gatewayFrom} share)",
                $"Parkwo's cut = NPR {flatFee:0.##} + price × {q.ParkwoPercent}%",
                taxLine,
                "Owner receives = price − Parkwo's cut − what the owner pays (gateway fee and/or tax)",
                "Parkwo receives = Parkwo's cut − what Parkwo pays (gateway fee and/or tax)",
                "Price = owner receives + Parkwo receives + gateway fee + tax"
            ];
        }
    }
}

/// <summary>Dropdown options and starting values for the rate calculator screen.</summary>
public sealed record RateCalculatorInitResponse(
    IReadOnlyList<ListModel<RateKnownAmount>> KnownAmounts,
    IReadOnlyList<ListModel<RateTaxBase>> TaxBases,
    IReadOnlyList<ListModel<RateGatewayPaidBy>> GatewayPaidBy,
    decimal ParkwoFlatFeeNpr);

public sealed record GetRateCalculatorInitQuery : IRequestResult<GetRateCalculatorInitQuery, RateCalculatorInitResponse>;

public sealed class GetRateCalculatorInitQueryHandler(SystemSettingsSnapshot settings)
    : IRequestResultHandler<GetRateCalculatorInitQuery, RateCalculatorInitResponse>
{
    public Task<Result<RateCalculatorInitResponse>> Handle(
        GetRateCalculatorInitQuery request,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Result<RateCalculatorInitResponse>.Success(new RateCalculatorInitResponse(
            ListModel<RateKnownAmount>.FromEnum(),
            ListModel<RateTaxBase>.FromEnum(),
            ListModel<RateGatewayPaidBy>.FromEnum(),
            settings.PlatformFlatFeeNpr)));
}

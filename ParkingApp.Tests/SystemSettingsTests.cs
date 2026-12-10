using ParkingApp.Application.Settings;

namespace ParkingApp.Tests;

public class SystemSettingsTests
{
    [Fact]
    public void Defaults_match_the_values_the_apps_used_before()
    {
        var s = SystemSettingsSnapshot.Defaults;

        Assert.Equal(40m, s.Pricing.TwoWheelerPricePerHourNpr);
        Assert.Equal(100m, s.Pricing.FourWheelerPricePerHourNpr);
        Assert.Equal(new BookingLimits(5, 10, 24, 168, 7), s.Booking);
        Assert.Equal(new GateGrace(15, 30, 10), s.Gate);
        Assert.Equal(3, s.Payout.HoldingDays);
        Assert.Equal(500m, s.Payout.MinimumWithdrawalNpr);
        Assert.Equal(10m, s.Payout.TransferFeeNpr);
        Assert.Equal(2m, s.Standards.TwoWheelerAreaSqM);
        Assert.Equal(12.5m, s.Standards.FourWheelerAreaSqM);
        Assert.Equal(5, s.Upload.MaxImageSizeInMB);
        Assert.Equal(["jpg", "jpeg", "png"], s.Upload.AllowedImageTypes);
        Assert.Equal(1d, s.Nearby.NearMeRadiusKm);
        Assert.Equal(new OtpLimits(5, 15, 20, 15, 3, 60), s.Otp);
        Assert.Equal(5m, s.PlatformFlatFeeNpr);
    }

    [Fact]
    public void Every_default_passes_its_own_checks()
    {
        Assert.All(SystemSettingCatalog.All, d =>
        {
            var (value, error) = SystemSettingCatalog.Normalize(d, d.DefaultValue);
            Assert.Null(error);
            Assert.Equal(d.DefaultValue, value);
        });
    }

    [Fact]
    public void Saved_values_override_defaults_and_invalid_ones_fall_back()
    {
        var s = new SystemSettingsSnapshot(new Dictionary<string, string>
        {
            [SettingKeys.MinimumWithdrawalNpr] = "1000",
            [SettingKeys.OverstayGraceMinutes] = "-5",      // below its minimum
            ["Removed.Setting"] = "x"
        });

        Assert.Equal(1000m, s.Payout.MinimumWithdrawalNpr);
        Assert.Equal(10, s.Gate.OverstayMinutes);
        Assert.True(s.IsOverridden(SettingKeys.MinimumWithdrawalNpr));
        Assert.False(s.IsOverridden(SettingKeys.OverstayGraceMinutes));
    }

    [Theory]
    [InlineData(SettingKeys.MaxWalkInHours, "12", "12", null)]
    [InlineData(SettingKeys.MaxWalkInHours, "1.5", null, "whole number")]
    [InlineData(SettingKeys.MaxWalkInHours, "0", null, "at least 1")]
    [InlineData(SettingKeys.TwoWheelerPricePerHourNpr, " 45.50 ", "45.5", null)]
    [InlineData(SettingKeys.TwoWheelerPricePerHourNpr, "45.555", null, "2 decimal")]
    [InlineData(SettingKeys.AllowedImageTypes, ".JPG, png,png", "jpg,png", null)]
    [InlineData(SettingKeys.AllowedImageTypes, "jp g", null, "short codes")]
    [InlineData(SettingKeys.BankName, "  Nabil Bank ", "Nabil Bank", null)]
    public void Values_are_checked_and_normalized(string key, string raw, string? expected, string? errorPart)
    {
        var (value, error) = SystemSettingCatalog.Normalize(SystemSettingCatalog.ByKey[key], raw);

        Assert.Equal(expected, value);
        if (errorPart is null) Assert.Null(error);
        else Assert.Contains(errorPart, error);
    }
}

public class RateCalculatorTests
{
    private static RateCalculationResponse Calc(RateKnownAmount known, decimal amount,
        RateTaxBase taxBase = RateTaxBase.Price, RateGatewayPaidBy paidBy = RateGatewayPaidBy.Owner,
        decimal parkwoPercent = 10, decimal flatFee = 5)
    {
        var result = RateMath.Calculate(
            new CalculateRateQuery(known, amount, 2, 13, taxBase, paidBy, parkwoPercent), flatFee);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void Splits_a_price_and_the_parts_add_up()
    {
        var r = Calc(RateKnownAmount.OwnerPrice, 100).Result;

        Assert.Equal(2m, r.GatewayFeeNpr);         // 2% of 100
        Assert.Equal(13m, r.TaxNpr);               // 13% of 100
        Assert.Equal(15m, r.ParkwoCutNpr);         // 5 + 10% of 100
        Assert.Equal(15m, r.ParkwoReceivesNpr);
        Assert.Equal(70m, r.OwnerReceivesNpr);     // 100 - 15 - 2 - 13
        Assert.Equal(r.OwnerPriceNpr, r.OwnerReceivesNpr + r.ParkwoReceivesNpr + r.GatewayFeeNpr + r.TaxNpr);
    }

    [Theory]
    [InlineData(RateTaxBase.Price, RateGatewayPaidBy.Owner)]
    [InlineData(RateTaxBase.ParkwoCut, RateGatewayPaidBy.Parkwo)]
    public void Works_backwards_from_either_share(RateTaxBase taxBase, RateGatewayPaidBy paidBy)
    {
        var forward = Calc(RateKnownAmount.OwnerPrice, 250, taxBase, paidBy).Result;

        var fromOwner = Calc(RateKnownAmount.OwnerReceives, forward.OwnerReceivesNpr, taxBase, paidBy).Result;
        var fromParkwo = Calc(RateKnownAmount.ParkwoReceives, forward.ParkwoReceivesNpr, taxBase, paidBy).Result;

        Assert.Equal(250m, fromOwner.OwnerPriceNpr);
        Assert.Equal(250m, fromParkwo.OwnerPriceNpr);
    }

    [Fact]
    public void Reports_per_rupee_effect_break_even_and_chart()
    {
        var r = Calc(RateKnownAmount.OwnerPrice, 100);

        Assert.Equal(0.75m, r.PerRupeeOfPrice.OwnerReceivesNpr);   // 1 - 2% - 13% - 10%
        Assert.Equal(6.67m, r.BreakEven.OwnerStartsEarningAtNpr);  // 5 / 0.75
        Assert.Equal(21, r.Chart.Count);
        Assert.Equal(200m, r.Chart[^1].OwnerPriceNpr);
    }

    [Fact]
    public void Refuses_a_parkwo_target_when_parkwo_gains_nothing_from_price()
    {
        var result = RateMath.Calculate(
            new CalculateRateQuery(RateKnownAmount.ParkwoReceives, 20, 2, 13), 5);

        Assert.False(result.IsSuccess);
        Assert.Equal(422, result.StatusCode);
    }
}

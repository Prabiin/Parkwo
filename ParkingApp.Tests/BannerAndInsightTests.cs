using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ParkingApp.Application.BackOffice.Commands.DeleteReview;
using ParkingApp.Domain;
using ParkingApp.Domain.BackOffice.Menu;
using ParkingApp.Infrastructure.Persistence;

namespace ParkingApp.Tests;

/// <summary>
/// Banners, review moderation and the BackOffice menu seed that gates the
/// insight pages.
/// </summary>
public class BannerAndInsightTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_active_banner_without_a_window_is_live()
        => Assert.True(new Banner().IsLiveAt(Now));

    [Fact]
    public void An_inactive_or_deleted_banner_is_never_live()
    {
        Assert.False(new Banner { IsActive = false }.IsLiveAt(Now));
        Assert.False(new Banner { IsDeleted = true }.IsLiveAt(Now));
    }

    [Fact]
    public void A_banner_is_live_from_its_start_inclusive_until_its_end_exclusive()
    {
        var banner = new Banner { StartsAtUtc = Now, EndsAtUtc = Now.AddDays(1) };

        Assert.False(banner.IsLiveAt(Now.AddTicks(-1)));
        Assert.True(banner.IsLiveAt(Now));
        Assert.True(banner.IsLiveAt(Now.AddDays(1).AddTicks(-1)));
        Assert.False(banner.IsLiveAt(Now.AddDays(1)));
    }

    [Fact]
    public void Removing_the_last_review_clears_the_facility_rating()
        => Assert.Equal((null, 0), ReviewRating.Aggregate([]));

    [Fact]
    public void The_facility_rating_is_the_average_of_the_remaining_reviews_to_one_decimal()
        => Assert.Equal((3.7, 3), ReviewRating.Aggregate([5, 4, 2]));

    [Theory]
    [InlineData("Bookings", "List")]
    [InlineData("Bookings", "View")]
    [InlineData("Payments", "List")]
    [InlineData("Payments", "View")]
    [InlineData("OverstayPayments", "List")]
    [InlineData("OverstayPayments", "View")]
    [InlineData("Reviews", "List")]
    [InlineData("Reviews", "View")]
    [InlineData("Reviews", "Delete")]
    [InlineData("Banners", "List")]
    [InlineData("Banners", "View")]
    [InlineData("Banners", "Add")]
    [InlineData("Banners", "Edit")]
    [InlineData("Banners", "Delete")]
    [InlineData("AuditLog", "List")]
    [InlineData("AuditLog", "View")]
    [InlineData("Promotions", "List")]
    [InlineData("Complaints", "List")]
    [InlineData("DefaultValues", "View")]
    [InlineData("DefaultValues", "Edit")]
    [InlineData("RateCalculator", "View")]
    [InlineData("JobStatus", "View")]
    [InlineData("ParkingChargeRules", "List")]
    [InlineData("ParkingChargeRules", "View")]
    [InlineData("ParkingChargeRules", "Add")]
    [InlineData("ParkingChargeRules", "Edit")]
    [InlineData("ParkingChargeRules", "Delete")]
    public void Every_permission_an_endpoint_demands_is_seeded(string menuKey, string actionKey)
    {
        var actions = SeedOf<BackOfficeMenuAction>();

        Assert.Contains(actions, a => (string)a["MenuKey"]! == menuKey && (string)a["ActionKey"]! == actionKey);
    }

    [Fact]
    public void Every_seeded_action_belongs_to_a_seeded_menu_and_ids_are_unique()
    {
        var menus = SeedOf<BackOfficeMenu>();
        var actions = SeedOf<BackOfficeMenuAction>();
        var menuKeys = menus.Select(m => (string)m["Key"]!).ToHashSet();

        Assert.All(actions, a => Assert.Contains((string)a["MenuKey"]!, menuKeys));
        Assert.Equal(menus.Count, menus.Select(m => (Guid)m["Id"]!).Distinct().Count());
        Assert.Equal(actions.Count, actions.Select(a => (Guid)a["Id"]!).Distinct().Count());
        Assert.Equal(actions.Count,
            actions.Select(a => $"{a["MenuKey"]}:{a["ActionKey"]}").Distinct().Count());
    }

    private static List<IDictionary<string, object?>> SeedOf<T>()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only", o => o.UseNetTopologySuite())
            .Options;
        using var context = new ApplicationDbContext(options);

        return context.GetService<IDesignTimeModel>().Model
            .FindEntityType(typeof(T))!
            .GetSeedData()
            .Select(d => (IDictionary<string, object?>)d.ToDictionary(kv => kv.Key, kv => (object?)kv.Value))
            .ToList();
    }
}

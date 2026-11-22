using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Jobs.Birthday;
using ParkingApp.Application.ParkingProviders;
using ParkingApp.Application.ParkingProviders.Commands.Create;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure.Persistence;
using ParkingApp.Job.Scheduling;

namespace ParkingApp.Tests;

/// <summary>
/// Review eligibility, provider payout accounts, and the birthday job. Query
/// shapes are checked against the real Npgsql provider (no database is
/// opened) so a query Postgres cannot run fails here rather than in production.
/// </summary>
public class OwnerAndJobsTests
{
    private static ApplicationDbContext NewContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=never-opened", o => o.UseNetTopologySuite())
            .Options);

    private static PayoutAccountInput Account(string number = "0123 4567-8901 2345")
        => new("Nabil Bank", "Thamel", "Aarati Shrestha", number);

    // ---- Reviews ----

    [Fact]
    public void Review_eligibility_queries_translate_to_sql()
    {
        using var context = NewContext();
        var userId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var providerId = Guid.NewGuid();

        var ownSide = context.ParkingProviders
            .Where(p => p.Id == providerId
                        && (p.OwnerUserId == userId
                            || (p.OwnerOrganizationId != null
                                && context.UserOrganizations.Any(m =>
                                    m.OrganizationId == p.OwnerOrganizationId && m.UserId == userId))))
            .ToQueryString();

        var completedStay = context.Bookings
            .Where(b => b.UserId == userId
                        && b.FacilityId == facilityId
                        && b.Status == BookingStatusEnum.Completed
                        && context.Payments.Any(p => p.BookingId == b.Id && p.Status == PaymentStatusEnum.Completed))
            .ToQueryString();

        Assert.Contains("ParkingProviders", ownSide);
        Assert.Contains("Payments", completedStay);
    }

    // ---- Payout account ----

    [Fact]
    public void Registering_a_provider_requires_a_payout_account()
    {
        var validator = new CreateParkingProviderCommandValidator();

        Assert.True(validator.Validate(new CreateParkingProviderCommand(
            ProviderTypeEnum.Individual, null, Account(), PayoutFrequencyEnum.Weekly)).IsValid);
        Assert.False(validator.Validate(new CreateParkingProviderCommand(
            ProviderTypeEnum.Individual, null, null!, PayoutFrequencyEnum.Weekly)).IsValid);
        Assert.False(validator.Validate(new CreateParkingProviderCommand(
            ProviderTypeEnum.Individual, null, Account("12"), PayoutFrequencyEnum.Weekly)).IsValid);
        Assert.False(validator.Validate(new CreateParkingProviderCommand(
            ProviderTypeEnum.Individual, null, Account(), (PayoutFrequencyEnum)9)).IsValid);
    }

    [Fact]
    public void Account_numbers_are_normalised_and_masked()
    {
        var number = PayoutAccountInputValidator.Normalize("0123 4567-8901 2345");

        Assert.Equal("0123456789012345", number);
        Assert.Equal("••••••••••••2345", ParkingProvider.MaskAccountNumber(number));
    }

    [Fact]
    public void Changing_the_account_clears_verification_but_resaving_it_does_not()
    {
        var provider = new ParkingProvider { ProviderType = ProviderTypeEnum.Individual };
        provider.SetPayoutAccount("Nabil Bank", "Thamel", "Aarati Shrestha", "0123456789012345");
        provider.MarkPayoutAccountVerified(DateTimeOffset.UtcNow);

        provider.SetPayoutAccount("Nabil Bank", "Kamalpokhari", "Aarati Shrestha", "0123456789012345");
        Assert.NotNull(provider.PayoutAccountVerifiedAtUtc);

        provider.SetPayoutAccount("Nabil Bank", "Thamel", "Aarati Shrestha", "9999456789012345");
        Assert.Null(provider.PayoutAccountVerifiedAtUtc);
    }

    // ---- Birthday job ----

    [Fact]
    public void Birthday_email_greets_by_first_name()
    {
        Assert.StartsWith("Hi Aarati,", BirthdayGreetingService.BuildBody("Aarati Shrestha"));
        Assert.StartsWith("Hi there,", BirthdayGreetingService.BuildBody(null));
    }

    [Fact]
    public void Birthday_filter_on_date_parts_translates_to_sql()
    {
        using var context = NewContext();

        var sql = context.Users
            .Where(u => u.Email != null
                        && u.DateOfBirth != null
                        && (u.LastBirthdayGreetingYear == null || u.LastBirthdayGreetingYear < 2026)
                        && u.DateOfBirth!.Value.Month == 11
                        && u.DateOfBirth!.Value.Day == 22)
            .ToQueryString();

        Assert.Contains("DateOfBirth", sql);
    }

    [Fact]
    public void Daily_schedule_runs_at_the_kathmandu_time()
    {
        var schedule = new DailySchedule(new TimeOnly(8, 0));

        // 01:00 UTC = 06:45 Kathmandu, before 08:00: runs today at 02:15 UTC.
        var early = new DateTimeOffset(2026, 11, 22, 1, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 2, 15, 0, TimeSpan.Zero), schedule.NextRunAfter(early));
        Assert.False(schedule.IsDueToday(early));

        // 05:00 UTC = 10:45 Kathmandu, after 08:00: next run is tomorrow.
        var late = new DateTimeOffset(2026, 11, 22, 5, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 11, 23, 2, 15, 0, TimeSpan.Zero), schedule.NextRunAfter(late));
        Assert.True(schedule.IsDueToday(late));
    }
}

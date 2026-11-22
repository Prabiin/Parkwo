using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using ParkingApp.Application.Jobs.Withdrawals;
using ParkingApp.Application.ParkingProviders.Earnings;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;
using ParkingApp.Infrastructure;
using ParkingApp.Infrastructure.Persistence;

namespace ParkingApp.Tests;

/// <summary>
/// Owner withdrawals: the status flow, payout periods, the receipt, the SQL
/// the earnings queries produce, and the start-up check for missing secrets.
/// </summary>
public class WithdrawalTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reviewer = Guid.NewGuid();

    private static WithdrawalRequest NewRequest(decimal earnings = 1000m, decimal fee = 10m)
        => WithdrawalRequest.Create(
            Guid.NewGuid(), Guid.NewGuid(), null, Now.AddDays(-1),
            earnings, 0m, 0m, earnings, fee, 12,
            "Nabil Bank", "Thamel", "Aarati Shrestha", "0123456789012345", Now);

    // ---- Status flow ----

    [Fact]
    public void Happy_path_runs_requested_approved_processing_sent_paid()
    {
        var w = NewRequest();
        Assert.Equal(WithdrawalStatusEnum.Requested, w.Status);
        Assert.Equal(990m, w.NetPayoutNpr);

        w.Approve(Reviewer, "Checked", Now);
        w.StartProcessing(Now);
        w.MarkSentToBank("MANUAL-1", Now);
        w.MarkPaid(Reviewer, "NBL-778899", Now);

        Assert.Equal(WithdrawalStatusEnum.Paid, w.Status);
        Assert.Equal("NBL-778899", w.BankReference);
        Assert.False(w.IsOpen);
    }

    [Fact]
    public void Only_a_requested_withdrawal_can_be_cancelled_or_reviewed()
    {
        var w = NewRequest();
        w.Approve(Reviewer, null, Now);

        Assert.Throws<InvalidOperationException>(() => w.Cancel(Now));
        Assert.Throws<InvalidOperationException>(() => w.Reject(Reviewer, "late", Now));
        Assert.Throws<InvalidOperationException>(() => w.Approve(Reviewer, null, Now));
    }

    [Fact]
    public void The_job_cannot_skip_approval()
    {
        var w = NewRequest();

        Assert.Throws<InvalidOperationException>(() => w.StartProcessing(Now));
        Assert.Throws<InvalidOperationException>(() => w.MarkPaid(Reviewer, null, Now));
    }

    [Fact]
    public void Failure_is_only_possible_once_at_the_bank()
    {
        var w = NewRequest();
        Assert.Throws<InvalidOperationException>(() => w.MarkFailed(null, "x", Now));

        w.Approve(Reviewer, null, Now);
        w.StartProcessing(Now);
        w.MarkFailed(null, "Account closed", Now);

        Assert.Equal(WithdrawalStatusEnum.Failed, w.Status);
        Assert.Contains(WithdrawalStatusEnum.Failed, WithdrawalRequest.ReleasedStatuses);
    }

    [Fact]
    public void A_withdrawal_must_pay_more_than_its_fee()
    {
        Assert.Throws<InvalidOperationException>(() => NewRequest(earnings: 10m, fee: 10m));
    }

    [Fact]
    public void Open_and_released_statuses_do_not_overlap_and_cover_all_but_paid()
    {
        var all = Enum.GetValues<WithdrawalStatusEnum>();
        var covered = WithdrawalRequest.OpenStatuses.Concat(WithdrawalRequest.ReleasedStatuses).ToList();

        Assert.Empty(WithdrawalRequest.OpenStatuses.Intersect(WithdrawalRequest.ReleasedStatuses));
        Assert.Equal(all.Except([WithdrawalStatusEnum.Paid]).OrderBy(s => s), covered.OrderBy(s => s));
    }

    // ---- Payout periods (Kathmandu, UTC+5:45) ----

    [Fact]
    public void Weekly_periods_start_on_sunday_and_wait_out_the_holding_days()
    {
        // Sun 22 Nov 2026 06:00 UTC = 11:45 Kathmandu. Week started today 00:00 local
        // (21 Nov 18:15 UTC). With 3 holding days, last week's earnings are not yet
        // withdrawable, so the cutoff is the start of last week.
        var (until, nextRelease) = PayoutPeriods.Cutoff(PayoutFrequencyEnum.Weekly, Now, holdingDays: 3);

        Assert.Equal(new DateTimeOffset(2026, 11, 14, 18, 15, 0, TimeSpan.Zero), until);
        Assert.Equal(new DateTimeOffset(2026, 11, 24, 18, 15, 0, TimeSpan.Zero), nextRelease);
    }

    [Fact]
    public void Monthly_periods_close_at_the_start_of_the_calendar_month()
    {
        // With no holding days, everything before 1 Nov 00:00 Kathmandu is withdrawable.
        var (until, nextRelease) = PayoutPeriods.Cutoff(PayoutFrequencyEnum.Monthly, Now, holdingDays: 0);

        Assert.Equal(new DateTimeOffset(2026, 10, 31, 18, 15, 0, TimeSpan.Zero), until);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 18, 15, 0, TimeSpan.Zero), nextRelease);
    }

    // ---- Receipt ----

    [Fact]
    public void The_receipt_shows_the_breakdown_and_masks_the_account()
    {
        var w = NewRequest();
        w.Approve(Reviewer, null, Now);
        w.StartProcessing(Now);
        w.MarkSentToBank("MANUAL-1", Now);
        w.MarkPaid(Reviewer, "NBL-1", Now);

        var body = WithdrawalProcessingService.BuildReceipt(w, "Aarati Shrestha");

        Assert.Contains("Your earnings          NPR 1000.00", body);
        Assert.Contains("Bank transfer fee    − NPR 10.00", body);
        Assert.Contains("Paid to you            NPR 990.00", body);
        Assert.Contains("2345", body);
        Assert.DoesNotContain("0123456789012345", body);
    }

    // ---- SQL translation (no database opened) ----

    [Fact]
    public void Earnings_and_open_request_queries_translate_to_sql()
    {
        using var context = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseNpgsql("Host=localhost;Database=never-opened", o => o.UseNetTopologySuite())
                .Options);
        var providerId = Guid.NewGuid();

        var earnings = context.Payments
            .Where(p => p.Status == PaymentStatusEnum.Completed
                        && p.Booking!.Facility!.ProviderId == providerId
                        && p.PaidAtUtc < Now)
            .Select(p => new { p.AmountPaisa, p.Booking!.PlatformFeeNpr })
            .ToQueryString();

        var open = context.WithdrawalRequests
            .Where(w => w.ProviderId == providerId && WithdrawalRequest.OpenStatuses.Contains(w.Status))
            .ToQueryString();

        var withdrawnUntil = context.WithdrawalRequests
            .Where(w => w.ProviderId == providerId && !WithdrawalRequest.ReleasedStatuses.Contains(w.Status))
            .Select(w => (DateTimeOffset?)w.EarningsUntilUtc)
            .ToQueryString();

        Assert.Contains("ParkingFacilities", earnings);
        Assert.Contains("WithdrawalRequests", open);
        Assert.Contains("EarningsUntilUtc", withdrawnUntil);
    }

    // ---- Secrets ----

    [Fact]
    public void Startup_names_every_missing_secret()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Issuer"] = "ParkingApp" })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddInfrastructure(configuration, new FakeEnvironment()));

        Assert.Contains("Jwt__Secret", ex.Message);
        Assert.Contains("ConnectionStrings__DefaultConnection", ex.Message);
        Assert.Contains("Minio__SecretKey", ex.Message);
    }

    private sealed class FakeEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "ParkingApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

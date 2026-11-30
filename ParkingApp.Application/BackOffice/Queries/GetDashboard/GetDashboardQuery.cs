using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetDashboard;

public sealed record DashboardCardResponse(string Key, string Title, object Data);

public sealed record DashboardTrendPoint(string Date, int Count);

public sealed record DashboardRiderTrendResponse(
    int Today,
    int Yesterday,
    int Change,
    double ChangePercent,
    IReadOnlyList<DashboardTrendPoint> Last7Days);

public sealed record DashboardEarningPoint(
    string Date,
    decimal OnlineNpr,
    decimal CashNpr,
    decimal TotalNpr);

public sealed record DashboardEarningsTrendResponse(
    decimal OnlineNpr,
    decimal CashNpr,
    decimal TotalNpr,
    IReadOnlyList<DashboardEarningPoint> Last7Days);

public sealed record GetDashboardResponse(
    BackOfficeAccountTypeEnum AccountType,
    Guid? CustomerProviderId,
    IReadOnlyList<DashboardCardResponse> Cards);

public sealed record GetDashboardQuery : IRequestResult<GetDashboardQuery, GetDashboardResponse>;

public sealed class GetDashboardQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    : IRequestResultHandler<GetDashboardQuery, GetDashboardResponse>
{
    public async Task<Result<GetDashboardResponse>> Handle(GetDashboardQuery request, CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.GetAsync(context, currentUser.UserId, cancellationToken);
        if (scope is null)
            return Result<GetDashboardResponse>.Failure("Unauthorized.", 401);

        var isClient = scope.AccountType == BackOfficeAccountTypeEnum.ClientUser;
        if (isClient && scope.CustomerProviderId is null)
            return Result<GetDashboardResponse>.Failure("Client account is not linked to a provider.", 403);

        var permissions = await GetPermissionsAsync(scope.UserId, cancellationToken);
        var cards = new List<DashboardCardResponse>();

        async Task AddCard(string menuKey, string action, string key, string title, Func<Task<object>> dataFactory)
        {
            if (!HasPermission(permissions, menuKey, action)) return;
            if (isClient && !IsClientAllowed(menuKey)) return;
            cards.Add(new DashboardCardResponse(key, title, await dataFactory()));
        }

        var providerId = scope.CustomerProviderId;

        await AddCard("Facilities", "List", "facilities", "Facilities", async () =>
        {
            var q = context.ParkingFacilities.AsNoTracking();
            if (isClient) q = q.Where(f => f.ProviderId == providerId);
            return new
            {
                total = await q.CountAsync(cancellationToken),
                pending = await q.CountAsync(f => f.ApprovalStatus == ApprovalStatusEnum.Pending, cancellationToken),
                verified = await q.CountAsync(f => f.ApprovalStatus == ApprovalStatusEnum.Verified, cancellationToken),
            };
        });

        await AddCard("Bookings", "List", "bookings", "Bookings", async () =>
        {
            var q = context.Bookings.AsNoTracking();
            if (isClient) q = q.Where(b => b.Facility!.ProviderId == providerId);
            return new
            {
                total = await q.CountAsync(cancellationToken),
                active = await q.CountAsync(b => b.Status == BookingStatusEnum.Active, cancellationToken),
                completed = await q.CountAsync(b => b.Status == BookingStatusEnum.Completed, cancellationToken),
            };
        });

        await AddCard("Payments", "List", "payments", "Payments", async () =>
        {
            var prepaid = context.Payments.AsNoTracking();
            var overstay = context.OverstayPayments.AsNoTracking();
            if (isClient)
            {
                prepaid = prepaid.Where(p => p.Booking!.Facility!.ProviderId == providerId);
                overstay = overstay.Where(p => p.Booking!.Facility!.ProviderId == providerId);
            }

            var completedPrepaid = prepaid.Where(p => p.Status == PaymentStatusEnum.Completed);
            var completedOverstay = overstay.Where(p => p.Status == PaymentStatusEnum.Completed);

            var onlinePaisa = await completedPrepaid
                .Where(p => p.Method == PaymentMethodEnum.Online)
                .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0L;
            onlinePaisa += await completedOverstay
                .Where(p => p.Method == PaymentMethodEnum.Online)
                .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0L;

            var cashPaisa = await completedPrepaid
                .Where(p => p.Method == PaymentMethodEnum.Cash)
                .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0L;
            cashPaisa += await completedOverstay
                .Where(p => p.Method == PaymentMethodEnum.Cash)
                .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0L;

            return new
            {
                total = await prepaid.CountAsync(cancellationToken) + await overstay.CountAsync(cancellationToken),
                completed = await completedPrepaid.CountAsync(cancellationToken) + await completedOverstay.CountAsync(cancellationToken),
                grossAmountNpr = BookingPricing.ToNpr(onlinePaisa + cashPaisa),
                onlineAmountNpr = BookingPricing.ToNpr(onlinePaisa),
                cashAmountNpr = BookingPricing.ToNpr(cashPaisa),
                onlineCompleted = await completedPrepaid.CountAsync(p => p.Method == PaymentMethodEnum.Online, cancellationToken)
                                  + await completedOverstay.CountAsync(p => p.Method == PaymentMethodEnum.Online, cancellationToken),
                cashCompleted = await completedPrepaid.CountAsync(p => p.Method == PaymentMethodEnum.Cash, cancellationToken)
                                + await completedOverstay.CountAsync(p => p.Method == PaymentMethodEnum.Cash, cancellationToken),
            };
        });

        await AddCard("Payments", "List", "earnings", "Earnings", async () =>
            await GetEarningsTrendAsync(isClient, providerId, cancellationToken));

        await AddCard("Withdrawals", "List", "withdrawals", "Withdrawals", async () =>
        {
            var q = context.WithdrawalRequests.AsNoTracking();
            if (isClient) q = q.Where(w => w.ProviderId == providerId);
            return new
            {
                total = await q.CountAsync(cancellationToken),
                requested = await q.CountAsync(w => w.Status == WithdrawalStatusEnum.Requested, cancellationToken),
                paid = await q.CountAsync(w => w.Status == WithdrawalStatusEnum.Paid, cancellationToken),
            };
        });

        await AddCard("Reviews", "List", "reviews", "Reviews", async () =>
        {
            var q = context.ParkingFacilityReviews.AsNoTracking();
            if (isClient) q = q.Where(r => r.Facility!.ProviderId == providerId);
            return new
            {
                total = await q.CountAsync(cancellationToken),
                averageRating = await q.AverageAsync(r => (double?)r.Rating, cancellationToken) ?? 0d,
            };
        });

        if (!isClient)
        {
            await AddCard("Providers", "List", "providers", "Providers", async () =>
            {
                var q = context.ParkingProviders.AsNoTracking();
                return new { total = await q.CountAsync(cancellationToken) };
            });

            await AddCard("Organizations", "List", "organizations", "Organizations", async () =>
            {
                var q = context.Organizations.AsNoTracking();
                return new
                {
                    total = await q.CountAsync(cancellationToken),
                    pending = await q.CountAsync(o => o.ApprovalStatus == ApprovalStatusEnum.Pending, cancellationToken),
                };
            });

            await AddCard("Riders", "List", "rider-growth", "Rider Growth", async () =>
                await GetRiderTrendAsync(cancellationToken));

            await AddCard("Riders", "List", "riders", "Riders", async () =>
            {
                var q = context.Users.AsNoTracking();
                return new { total = await q.CountAsync(cancellationToken) };
            });

            await AddCard("User", "List", "users", "BackOffice Users", async () =>
            {
                var q = context.BackOfficeUsers.AsNoTracking().Where(u => !u.IsDeleted);
                return new
                {
                    total = await q.CountAsync(cancellationToken),
                    active = await q.CountAsync(u => u.IsActive, cancellationToken),
                };
            });
        }

        return Result<GetDashboardResponse>.Success(new GetDashboardResponse(scope.AccountType, scope.CustomerProviderId, cards));
    }

    private async Task<DashboardRiderTrendResponse> GetRiderTrendAsync(CancellationToken cancellationToken)
    {
        var today = LocalTime.Today();
        var start = LocalTime.StartOfLocalDayUtc(today.AddDays(-6));

        var createdAtUtc = await context.Users
            .AsNoTracking()
            .Where(u => u.CreatedAtUtc >= start)
            .Select(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var points = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = today.AddDays(offset - 6);
                return new DashboardTrendPoint(
                    date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    createdAtUtc.Count(utc => LocalTime.LocalDateOf(utc) == date));
            })
            .ToList();

        var todayCount = points[^1].Count;
        var yesterdayCount = points[^2].Count;
        var change = todayCount - yesterdayCount;
        var changePercent = yesterdayCount == 0
            ? todayCount == 0 ? 0d : 100d
            : Math.Round(change * 100d / yesterdayCount, 1);

        return new DashboardRiderTrendResponse(todayCount, yesterdayCount, change, changePercent, points);
    }

    private async Task<DashboardEarningsTrendResponse> GetEarningsTrendAsync(
        bool isClient,
        Guid? providerId,
        CancellationToken cancellationToken)
    {
        var today = LocalTime.Today();
        var start = LocalTime.StartOfLocalDayUtc(today.AddDays(-6));

        var prepaid = context.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed && p.PaidAtUtc >= start);
        var overstay = context.OverstayPayments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed && p.PaidAtUtc >= start);

        if (isClient)
        {
            prepaid = prepaid.Where(p => p.Booking!.Facility!.ProviderId == providerId);
            overstay = overstay.Where(p => p.Booking!.Facility!.ProviderId == providerId);
        }

        var prepaidRows = await prepaid
            .Select(p => new EarningsRow(p.PaidAtUtc!.Value, p.AmountPaisa, p.Method))
            .ToListAsync(cancellationToken);
        var overstayRows = await overstay
            .Select(p => new EarningsRow(p.PaidAtUtc!.Value, p.AmountPaisa, p.Method))
            .ToListAsync(cancellationToken);

        var rows = prepaidRows.Concat(overstayRows).ToList();

        var points = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = today.AddDays(offset - 6);
                var dayRows = rows.Where(r => LocalTime.LocalDateOf(r.PaidAtUtc) == date).ToList();
                var onlinePaisa = dayRows
                    .Where(r => r.Method == PaymentMethodEnum.Online)
                    .Sum(r => r.AmountPaisa);
                var cashPaisa = dayRows
                    .Where(r => r.Method == PaymentMethodEnum.Cash)
                    .Sum(r => r.AmountPaisa);
                var online = BookingPricing.ToNpr(onlinePaisa);
                var cash = BookingPricing.ToNpr(cashPaisa);

                return new DashboardEarningPoint(
                    date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    online,
                    cash,
                    online + cash);
            })
            .ToList();

        return new DashboardEarningsTrendResponse(
            points.Sum(p => p.OnlineNpr),
            points.Sum(p => p.CashNpr),
            points.Sum(p => p.TotalNpr),
            points);
    }

    private async Task<HashSet<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var roleName = await context.BackOfficeRoles.AsNoTracking()
            .Where(r => r.IsActive && !r.IsDeleted && r.UserRoles.Any(ur => ur.UserId == userId && ur.User != null && !ur.User.IsDeleted))
            .Select(r => r.Name)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.Equals(roleName, "SuperAdmin", StringComparison.Ordinal))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "*:*" };

        var perms = await context.BackOfficeRoleMenuActions.AsNoTracking()
            .Where(r => r.Role.IsActive && !r.Role.IsDeleted
                        && r.Role.UserRoles.Any(ur => ur.UserId == userId && ur.User != null && !ur.User.IsDeleted)
                        && r.MenuAction != null && r.MenuAction.IsActive)
            .Select(r => r.MenuAction!.MenuKey + ":" + r.MenuAction.ActionKey)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new HashSet<string>(perms, StringComparer.OrdinalIgnoreCase);
    }

    private static bool HasPermission(HashSet<string> permissions, string menuKey, string action)
        => permissions.Contains("*:*") || permissions.Contains($"{menuKey}:{action}");

    private static bool IsClientAllowed(string menuKey)
        => menuKey is "Dashboard" or "Facilities" or "Bookings" or "Payments" or "OverstayPayments" or "Reviews" or "Withdrawals";

    private sealed record EarningsRow(DateTimeOffset PaidAtUtc, long AmountPaisa, PaymentMethodEnum Method);
}

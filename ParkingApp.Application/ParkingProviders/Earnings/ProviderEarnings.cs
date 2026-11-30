using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Earnings;

/// <summary>An owner's earnings over a time window, split the way the receipt shows it.</summary>
public sealed record EarningsBreakdown(
    decimal BookingRevenueNpr,
    decimal OverstayRevenueNpr,
    decimal PlatformFeeNpr,
    int PaidBookings,
    decimal OnlineRevenueNpr = 0m,
    decimal CashRevenueNpr = 0m)
{
    /// <summary>What the owner earned: bookings − Parkwo's fee + overstay.</summary>
    public decimal EarningsNpr => BookingRevenueNpr - PlatformFeeNpr + OverstayRevenueNpr;
}

/// <summary>
/// Computes a provider's earnings straight from completed gateway payments
/// across all of its lots, bucketed by when each payment was made. Refunded
/// and failed payments never count.
/// </summary>
public static class ProviderEarnings
{
    public static async Task<EarningsBreakdown> ComputeAsync(
        IApplicationDbContext context,
        Guid providerId,
        DateTimeOffset? fromUtc,
        DateTimeOffset untilUtc,
        CancellationToken cancellationToken)
    {
        var prepaid = context.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed
                        && p.Booking!.Facility!.ProviderId == providerId
                        && p.PaidAtUtc < untilUtc);

        var overstay = context.OverstayPayments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatusEnum.Completed
                        && p.Booking!.Facility!.ProviderId == providerId
                        && p.PaidAtUtc < untilUtc);

        if (fromUtc is { } from)
        {
            prepaid = prepaid.Where(p => p.PaidAtUtc >= from);
            overstay = overstay.Where(p => p.PaidAtUtc >= from);
        }

        var prepaidPaisa = await prepaid.SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var platformFee = await prepaid.SumAsync(p => (decimal?)p.Booking!.PlatformFeeNpr, cancellationToken) ?? 0m;
        var paidBookings = await prepaid.Select(p => p.BookingId).Distinct().CountAsync(cancellationToken);
        var overstayPaisa = await overstay.SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var prepaidOnlinePaisa = await prepaid
            .Where(p => p.Method == PaymentMethodEnum.Online)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var prepaidCashPaisa = await prepaid
            .Where(p => p.Method == PaymentMethodEnum.Cash)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var overstayOnlinePaisa = await overstay
            .Where(p => p.Method == PaymentMethodEnum.Online)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;
        var overstayCashPaisa = await overstay
            .Where(p => p.Method == PaymentMethodEnum.Cash)
            .SumAsync(p => (long?)p.AmountPaisa, cancellationToken) ?? 0;

        return new EarningsBreakdown(
            BookingPricing.ToNpr(prepaidPaisa),
            BookingPricing.ToNpr(overstayPaisa),
            platformFee,
            paidBookings,
            BookingPricing.ToNpr(prepaidOnlinePaisa + overstayOnlinePaisa),
            BookingPricing.ToNpr(prepaidCashPaisa + overstayCashPaisa));
    }

    /// <summary>
    /// Where the next withdrawal's window starts: the end of the latest
    /// withdrawal that still holds its earnings (anything not rejected,
    /// cancelled or failed). Null when the provider has never withdrawn.
    /// </summary>
    public static async Task<DateTimeOffset?> AlreadyWithdrawnUntilAsync(
        IApplicationDbContext context, Guid providerId, CancellationToken cancellationToken)
        => await context.WithdrawalRequests
            .AsNoTracking()
            .Where(w => w.ProviderId == providerId && !WithdrawalRequest.ReleasedStatuses.Contains(w.Status))
            .MaxAsync(w => (DateTimeOffset?)w.EarningsUntilUtc, cancellationToken);
}

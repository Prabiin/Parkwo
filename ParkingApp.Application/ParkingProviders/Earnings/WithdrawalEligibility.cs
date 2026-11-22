using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Configuration;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.ParkingProviders.Earnings;

/// <summary>
/// Everything the revenue page and the Withdraw button need, computed once so
/// the page and the request command can never disagree: what is withdrawable,
/// what is still pending, and whether the button is enabled (and if not, why).
/// </summary>
public sealed record WithdrawalEligibilityResult(
    DateTimeOffset? EarningsFromUtc,
    DateTimeOffset EarningsUntilUtc,
    DateTimeOffset NextReleaseAtUtc,
    EarningsBreakdown Available,
    decimal PendingEarningsNpr,
    decimal TransferFeeNpr,
    decimal NetPayoutNpr,
    WithdrawalRequest? OpenRequest,
    bool CanWithdraw,
    string? CannotWithdrawReason);

public static class WithdrawalEligibility
{
    public static async Task<WithdrawalEligibilityResult> EvaluateAsync(
        IApplicationDbContext context,
        ParkingProvider provider,
        PayoutSettings settings,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var (until, nextRelease) = PayoutPeriods.Cutoff(provider.PayoutFrequency, nowUtc, settings.HoldingDays);
        var from = await ProviderEarnings.AlreadyWithdrawnUntilAsync(context, provider.Id, cancellationToken);

        // Nothing new has closed since the last withdrawal.
        var available = from is { } f && f >= until
            ? new EarningsBreakdown(0, 0, 0, 0)
            : await ProviderEarnings.ComputeAsync(context, provider.Id, from, until, cancellationToken);

        var pendingFrom = from is { } pf && pf > until ? pf : until;
        var pending = await ProviderEarnings.ComputeAsync(context, provider.Id, pendingFrom, nowUtc, cancellationToken);

        var openRequest = await context.WithdrawalRequests
            .AsNoTracking()
            .Where(w => w.ProviderId == provider.Id && WithdrawalRequest.OpenStatuses.Contains(w.Status))
            .FirstOrDefaultAsync(cancellationToken);

        var fee = settings.TransferFeeNpr;
        var net = available.EarningsNpr - fee;

        string? reason = null;
        if (openRequest is not null)
            reason = $"You already have a withdrawal that is {openRequest.Status.ToDescription().ToLowerInvariant()}.";
        else if (!provider.HasPayoutAccount)
            reason = "Add a payout bank account first.";
        else if (provider.PayoutAccountVerifiedAtUtc is null)
            reason = "Your payout account is waiting for Parkwo to verify it.";
        else if (available.EarningsNpr < settings.MinimumWithdrawalNpr)
            reason = $"The minimum withdrawal is NPR {settings.MinimumWithdrawalNpr:0.##}. Smaller balances roll into your next period.";
        else if (net <= 0)
            reason = "Your balance does not cover the transfer fee yet.";

        return new WithdrawalEligibilityResult(
            from,
            until,
            nextRelease,
            available,
            pending.EarningsNpr,
            fee,
            Math.Max(0, net),
            openRequest,
            reason is null,
            reason);
    }
}

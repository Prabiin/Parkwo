using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Application.Settings;

namespace ParkingApp.Infrastructure.Settings;

/// <summary>
/// Holds the settings in memory. <see cref="SystemSettingsRefresher"/> reloads
/// them on start and every <see cref="RefreshInterval"/>, and a BackOffice save
/// reloads them at once, so reading a value never waits on the database.
/// </summary>
public sealed class SystemSettingsCache(
    IServiceScopeFactory scopeFactory,
    ILogger<SystemSettingsCache> logger) : ISystemSettings
{
    /// <summary>The most a change takes to reach the other process (API or job).</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);

    private volatile SystemSettingsSnapshot _current = SystemSettingsSnapshot.Defaults;

    public SystemSettingsSnapshot Current => _current;

    public async Task<SystemSettingsSnapshot> RefreshAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var rows = await context.SystemSettings
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var snapshot = new SystemSettingsSnapshot(rows);
        _current = snapshot;
        logger.LogDebug("Loaded {Count} saved setting(s).", rows.Count);
        return snapshot;
    }
}

/// <summary>Keeps <see cref="SystemSettingsCache"/> fresh in every process that runs the app.</summary>
public sealed class SystemSettingsRefresher(
    ISystemSettings settings,
    ILogger<SystemSettingsRefresher> logger) : BackgroundService
{
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        // Load before the app takes traffic, so the first requests already see
        // saved values rather than the defaults. Capped, so a database that is
        // down or slow never holds up start-up; the timer keeps retrying.
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        startup.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await TryRefreshAsync(startup.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Settings did not load within 5 seconds at start-up; using defaults until the next reload.");
        }
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(SystemSettingsCache.RefreshInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await TryRefreshAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    private async Task TryRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await settings.RefreshAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Keep the last good values (or the defaults) and try again next tick.
            logger.LogWarning(ex, "Could not reload settings; keeping the previous values.");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using WheeHunts.Domain.Play;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api;

/// <summary>
/// Ends games that nobody has touched for a long while, so a game that was started by scanning a code and then forgotten does
/// not sit among the running ones for ever (design document 3.7). Runs inside the API process, like the media sweep.
/// Settings: Play:IdleHours (default 12) and Play:IdleSweepMinutes (default 10).
/// </summary>
public sealed class IdleSessionSweeper(
    IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<IdleSessionSweeper> logger)
    : BackgroundService
{
    /// <summary>How long a game may sit untouched before it ends.</summary>
    public static TimeSpan IdleTimeout(IConfiguration configuration) =>
        configuration.GetValue<double?>("Play:IdleHours") is { } hours and > 0
            ? TimeSpan.FromHours(hours)
            : Session.DefaultIdleTimeout;

    /// <summary>
    /// Ends every active game that has been idle for <paramref name="idleFor"/> at <paramref name="now"/>; returns how many.
    /// A phone that acts at the very moment loses nothing: that game is simply not idle any more and is left alone.
    /// </summary>
    public static async Task<int> EndIdleAsync(
        WheeHuntsDbContext db, DateTimeOffset now, TimeSpan idleFor, CancellationToken cancellationToken)
    {
        var cutoff = now - idleFor;
        var ids = await db.Sessions.AsNoTracking()
            .Where(s => s.Status == SessionStatus.Active && s.LastActivityAt <= cutoff)
            .Select(s => s.Id)
            .ToListAsync(cancellationToken);

        var ended = 0;
        foreach (var id in ids)
        {
            var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
            if (session is not null && session.IsIdle(now, idleFor))
            {
                session.End(now);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    ended++;
                }
                catch (DbUpdateConcurrencyException)
                {
                    // A phone acted at the same moment, so the game is not idle after all.
                }
            }

            db.ChangeTracker.Clear();
        }

        return ended;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(configuration.GetValue("Play:IdleSweepMinutes", 10));
        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>();
                    var ended = await EndIdleAsync(db, clock.GetUtcNow(), IdleTimeout(configuration), stoppingToken);
                    if (ended > 0)
                    {
                        logger.LogInformation("Ended {Count} idle games.", ended);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // A failed sweep must not stop the host; the next tick tries again.
                    logger.LogError(e, "Ending idle games failed.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }
}

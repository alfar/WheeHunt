using Media.Domain.Assets;
using Media.Domain.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Media.Api;

/// <summary>
/// Deletes assets that nothing refers to: abandoned uploads, and images replaced or removed from a Scene. Runs inside
/// the API process, which is enough while there is one host. Settings: Media:Sweep:IntervalMinutes (default 60) and
/// Media:Sweep:GraceHours (default 24).
/// </summary>
internal sealed class AssetSweeper(
    IServiceScopeFactory scopes, IConfiguration configuration, ILogger<AssetSweeper> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(configuration.GetValue("Media:Sweep:IntervalMinutes", 60));
        var grace = configuration.GetValue<double?>("Media:Sweep:GraceHours") is { } hours
            ? TimeSpan.FromHours(hours)
            : MediaPolicy.SweepGrace;

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var deleted = await scope.ServiceProvider.GetRequiredService<IMediaService>()
                        .SweepAsync(grace, stoppingToken);
                    if (deleted > 0)
                    {
                        logger.LogInformation("Swept {Count} unreferenced media assets.", deleted);
                    }
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // A failed sweep must not stop the host; the next tick tries again.
                    logger.LogError(e, "Sweeping unreferenced media assets failed.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }
}

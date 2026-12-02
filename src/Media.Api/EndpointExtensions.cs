using System.Threading.RateLimiting;
using Media.Api.Files;
using Media.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;

namespace Media.Api;

/// <summary>
/// The Media bounded context: uploaded images and their signed addresses. It shares nothing with the other
/// contexts except ids: a signed-in request carries the user's id as
/// <see cref="System.Security.Claims.ClaimTypes.NameIdentifier"/>, a GUID, and files are referred to by a GUID.
/// </summary>
public static class EndpointExtensions
{
    internal const string UploadRateLimitPolicy = "media-upload";

    /// <summary>
    /// Registers services. The host must also call <c>app.UseRateLimiter()</c>, <c>app.UseAuthentication()</c> and
    /// <c>app.UseAuthorization()</c>, and <see cref="MapMediaEndpoints"/>. Authentication itself belongs to another
    /// context; Media only reads the user's id from the claims. The host must also register an implementation of
    /// <see cref="Media.Domain.Services.IMediaReferences"/>: without it the sweep and delete cannot tell what is in use.
    /// </summary>
    /// <param name="connectionString">Resolved lazily, when the database is first used.</param>
    /// <param name="allowEphemeralSigningKey">
    /// True only in development: lets the host start without Media:SigningKeys (see <see cref="MediaOptions"/>).
    /// </param>
    public static IServiceCollection AddMedia(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString, bool allowEphemeralSigningKey)
    {
        services.AddOptions<MediaOptions>()
            .BindConfiguration("Media")
            .Configure(o => o.AllowEphemeralKey = allowEphemeralSigningKey);
        services.AddMediaRepository(connectionString);
        services.AddHostedService<AssetSweeper>();

        // A limit per signed-in user (per client address if there is none), so one author cannot fill the disk.
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((limiter, configuration) =>
        {
            var permits = configuration.GetValue("Media:Upload:PermitsPerMinute", 30);
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(UploadRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                        ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permits,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/media").MapFileEndpoints();
        return app;
    }
}

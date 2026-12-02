using System.Security.Cryptography;
using Media.Domain.Services;
using Media.Domain.Signing;
using Media.Infrastructure.Imaging;
using Media.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Media.Infrastructure;

public static class ServiceExtensions
{
    /// <summary>
    /// The connection string is resolved when the context is first created, not when services are
    /// registered, so configuration supplied later (user-secrets, environment, tests) is honoured.
    /// Settings come from <see cref="MediaOptions"/>, which the caller binds.
    /// </summary>
    public static IServiceCollection AddMediaRepository(
        this IServiceCollection services, Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<MediaContext>((sp, options) =>
            options.UseNpgsql(connectionString(sp), MediaContextOptions.Configure));

        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
        services.AddSingleton<IBlobStore>(sp =>
        {
            var configured = sp.GetRequiredService<IOptions<MediaOptions>>().Value.StoragePath;
            return new LocalDiskBlobStore(configured ?? Path.Combine(AppContext.BaseDirectory, "media-data"));
        });
        services.AddSingleton(sp => CreateSigner(sp.GetRequiredService<IOptions<MediaOptions>>().Value));
        services.AddScoped<IMediaService, MediaService>();

        return services;
    }

    private static MediaUrlSigner CreateSigner(MediaOptions options)
    {
        var keys = options.SigningKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => Convert.FromBase64String(k.Trim()))
            .ToList();

        if (keys.Count == 0)
        {
            if (!options.AllowEphemeralKey)
            {
                throw new InvalidOperationException(
                    "Media:SigningKeys is not configured. Set Media:SigningKeys:0 to a base64 key of at least 32 bytes " +
                    "with user-secrets or an environment variable (for example: openssl rand -base64 32).");
            }

            keys.Add(RandomNumberGenerator.GetBytes(MediaUrlSigner.MinKeyBytes));
        }

        return new MediaUrlSigner(keys);
    }
}

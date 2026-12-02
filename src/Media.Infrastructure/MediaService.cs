using System.Security.Cryptography;
using Media.Domain;
using Media.Domain.Assets;
using Media.Domain.Services;
using Media.Domain.Signing;
using Media.Infrastructure.Imaging;
using Media.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure;

public sealed class MediaService(
    MediaContext db,
    IBlobStore blobs,
    IImageProcessor images,
    MediaUrlSigner signer,
    TimeProvider time) : IMediaService
{
    /// <summary>Two claims racing on one asset retry; this many collisions in a row means something is wrong.</summary>
    private const int MaxAttempts = 5;

    public async Task<MediaAsset> UploadAsync(
        Guid ownerId, Stream content, MediaVisibility visibility, CancellationToken cancellationToken = default)
    {
        var bytes = await ReadBoundedAsync(content, cancellationToken);
        var processed = images.Process(bytes);

        var asset = MediaAsset.Create(
            ownerId, visibility, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)),
            processed.Width, processed.Height, time.GetUtcNow());

        // Bytes first: a row without a file would be a broken image, a file without a row is only swept later.
        foreach (var (variant, data) in processed.Variants)
        {
            await blobs.WriteAsync(asset.Id, variant, data, cancellationToken);
        }

        try
        {
            db.Assets.Add(asset);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await blobs.DeleteAsync(asset.Id, CancellationToken.None);
            throw;
        }

        return asset;
    }

    public Task<MediaAsset?> FindAsync(MediaId id, CancellationToken cancellationToken = default) =>
        db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public Task ClaimAsync(MediaId id, Guid? mustBeOwnedBy = null, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, asset =>
        {
            // Someone else's file looks exactly like a missing one, so ids cannot be probed.
            if (mustBeOwnedBy is { } owner && !asset.IsOwnedBy(owner))
            {
                throw NotFound();
            }

            asset.Claim();
        }, cancellationToken);

    public Task ReleaseAsync(MediaId id, CancellationToken cancellationToken = default) =>
        ChangeAsync(id, asset => asset.Release(time.GetUtcNow()), cancellationToken);

    public async Task DeleteAsync(MediaId id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
            if (asset is null || !asset.IsOwnedBy(ownerId))
            {
                throw NotFound();
            }

            if (asset.IsClaimed)
            {
                throw new MediaException(
                    "media.in-use", "The file is still used and cannot be deleted.", MediaErrorKind.Conflict);
            }

            db.Assets.Remove(asset);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                // Claimed or released at the same moment: look again.
                db.ChangeTracker.Clear();
                continue;
            }

            await blobs.DeleteAsync(id, cancellationToken);
            return;
        }
    }

    public async Task<string> GetUrlAsync(MediaId id, string variant, CancellationToken cancellationToken = default)
    {
        if (!MediaVariant.IsKnown(variant))
        {
            throw VariantUnknown();
        }

        var asset = await FindAsync(id, cancellationToken) ?? throw NotFound();
        var path = $"/api/media/{id}/{variant}";
        if (asset.Visibility == MediaVisibility.Public)
        {
            return path;
        }

        var (expires, signature) = signer.Sign(id, variant, time.GetUtcNow());
        return $"{path}?exp={expires}&sig={signature}";
    }

    public async Task<int> SweepAsync(TimeSpan grace, CancellationToken cancellationToken = default)
    {
        var cutoff = time.GetUtcNow() - grace;
        var candidates = await db.Assets
            .AsNoTracking()
            .Where(a => a.ClaimCount == 0 && a.UnclaimedSince != null && a.UnclaimedSince <= cutoff)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var id in candidates)
        {
            db.ChangeTracker.Clear();
            var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
            if (asset is null || !asset.IsSweepable(time.GetUtcNow(), grace))
            {
                continue;
            }

            db.Assets.Remove(asset);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Claimed between the read and the delete: it is in use after all, so leave it.
                continue;
            }

            await blobs.DeleteAsync(id, cancellationToken);
            deleted++;
        }

        db.ChangeTracker.Clear();
        return deleted;
    }

    /// <summary>Loads the asset, applies a change and saves, starting over if another request changed it meanwhile.</summary>
    private async Task ChangeAsync(MediaId id, Action<MediaAsset> change, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw NotFound();
            change(asset);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream content, CancellationToken cancellationToken)
    {
        // One byte more than the limit is enough to tell that the upload is too big, without reading all of it.
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MediaPolicy.MaxUploadBytes)
            {
                throw new MediaException(
                    "media.file.too-large", "The file is too large.", MediaErrorKind.TooLarge,
                    new Dictionary<string, object?> { ["max"] = MediaPolicy.MaxUploadBytes / (1024 * 1024) });
            }
        }

        if (buffer.Length == 0)
        {
            throw new MediaException("media.file.required", "A file is required.");
        }

        return buffer.ToArray();
    }

    private static MediaException NotFound() =>
        new("media.not-found", "The file does not exist.", MediaErrorKind.NotFound);

    private static MediaException VariantUnknown() =>
        new("media.variant.unknown", "There is no such image size.", MediaErrorKind.NotFound);
}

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
    IMediaReferences references,
    TimeProvider time) : IMediaService
{
    /// <summary>How many ids are sent to the host's reference check at a time.</summary>
    private const int SweepBatchSize = 200;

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

    public async Task<IReadOnlySet<Guid>> FilterPublicAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var wanted = ids.Select(MediaId.From).ToList();
        var found = await db.Assets
            .AsNoTracking()
            .Where(a => a.Visibility == MediaVisibility.Public && wanted.Contains(a.Id))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        return found.Select(i => i.Value).ToHashSet();
    }

    public async Task<IReadOnlySet<Guid>> FilterUsableAsync(
        IReadOnlyCollection<Guid> ids, Guid userId, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var wanted = ids.Select(MediaId.From).ToList();
        var found = await db.Assets
            .AsNoTracking()
            .Where(a => (a.Visibility == MediaVisibility.Public || a.OwnerId == userId) && wanted.Contains(a.Id))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        return found.Select(i => i.Value).ToHashSet();
    }

    public async Task DeleteAsync(MediaId id, Guid ownerId, CancellationToken cancellationToken = default)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        // Someone else's file looks exactly like a missing one, so ids cannot be probed.
        if (asset is null || !asset.IsOwnedBy(ownerId))
        {
            throw NotFound();
        }

        if ((await references.FindReferencedAsync([id.Value], cancellationToken)).Count > 0)
        {
            throw new MediaException(
                "media.in-use", "The file is still used and cannot be deleted.", MediaErrorKind.Conflict);
        }

        // A delete statement, not Remove and SaveChanges: if the sweep deletes the same row at the same moment this
        // simply removes nothing, where tracking the entity would fail on the missing row.
        await db.Assets.Where(a => a.Id == id).ExecuteDeleteAsync(cancellationToken);
        await blobs.DeleteAsync(id, cancellationToken);
    }

    public async Task<string> GetUrlAsync(MediaId id, string variant, CancellationToken cancellationToken = default)
    {
        var urls = await GetUrlsAsync([id.Value], variant, cancellationToken);
        return urls.TryGetValue(id.Value, out var url) ? url : throw NotFound();
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetUrlsAsync(
        IReadOnlyCollection<Guid> ids, string variant, CancellationToken cancellationToken = default)
    {
        if (!MediaVariant.IsKnown(variant))
        {
            throw new MediaException(
                "media.variant.unknown", "There is no such image size.", MediaErrorKind.NotFound);
        }

        var urls = new Dictionary<Guid, string>();
        if (ids.Count == 0)
        {
            return urls;
        }

        var wanted = ids.Distinct().Select(MediaId.From).ToList();
        var found = await db.Assets
            .AsNoTracking()
            .Where(a => wanted.Contains(a.Id))
            .Select(a => new { a.Id, a.Visibility })
            .ToListAsync(cancellationToken);

        var now = time.GetUtcNow();
        foreach (var asset in found)
        {
            var path = $"/api/media/{asset.Id}/{variant}";
            if (asset.Visibility == MediaVisibility.Public)
            {
                urls[asset.Id.Value] = path;
                continue;
            }

            var (expires, signature) = signer.Sign(asset.Id, variant, now);
            urls[asset.Id.Value] = $"{path}?exp={expires}&sig={signature}";
        }

        return urls;
    }

    public async Task<int> SweepAsync(TimeSpan grace, CancellationToken cancellationToken = default)
    {
        var cutoff = time.GetUtcNow() - grace;
        var candidates = await db.Assets
            .AsNoTracking()
            .Where(a => a.CreatedAt <= cutoff)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var batch in candidates.Chunk(SweepBatchSize))
        {
            var used = await references.FindReferencedAsync(batch.Select(i => i.Value).ToList(), cancellationToken);
            foreach (var id in batch.Where(i => !used.Contains(i.Value)))
            {
                // Look again just before deleting: an author may have attached the image since the batch was
                // checked. The window is small but it is the one way a live image could be removed.
                if ((await references.FindReferencedAsync([id.Value], cancellationToken)).Count > 0)
                {
                    continue;
                }

                var removed = await db.Assets.Where(a => a.Id == id).ExecuteDeleteAsync(cancellationToken);
                if (removed > 0)
                {
                    await blobs.DeleteAsync(id, cancellationToken);
                    deleted++;
                }
            }
        }

        return deleted;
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
}

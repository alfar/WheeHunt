namespace Media.Domain.Assets;

/// <summary>
/// One stored image. Immutable: replacing an image creates a new asset and the owning context re-points its
/// reference, so a copied Blueprint can share an asset without either author changing it under the other.
/// Media does not track who uses an asset. The sweep asks the host which assets are still referenced
/// (<see cref="Services.IMediaReferences"/>), so there is no count that could drift.
/// </summary>
public sealed class MediaAsset
{
    public required MediaId Id { get; init; }

    /// <summary>The uploader's user id (a plain GUID; Media knows nothing else about users).</summary>
    public required Guid OwnerId { get; init; }

    public required MediaVisibility Visibility { get; init; }

    public required string ContentType { get; init; }

    /// <summary>Size of the original upload in bytes.</summary>
    public required long SizeBytes { get; init; }

    /// <summary>SHA-256 of the original upload, lower-case hex.</summary>
    public required string ContentHash { get; init; }

    /// <summary>Dimensions of the original after orientation was applied.</summary>
    public required int Width { get; init; }

    public required int Height { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    private MediaAsset() { ContentType = default!; ContentHash = default!; Id = default!; }

    public static MediaAsset Create(
        Guid ownerId, MediaVisibility visibility, long sizeBytes, string contentHash, int width, int height,
        DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("An asset needs an owner.", nameof(ownerId));
        }

        return new MediaAsset
        {
            Id = MediaId.New(),
            OwnerId = ownerId,
            Visibility = visibility,
            ContentType = MediaPolicy.StoredContentType,
            SizeBytes = sizeBytes,
            ContentHash = contentHash,
            Width = width,
            Height = height,
            CreatedAt = now,
        };
    }

    public bool IsOwnedBy(Guid userId) => OwnerId == userId;

    /// <summary>
    /// True once the asset is old enough to be checked for references. Younger assets are never swept, which
    /// gives an author time to upload an image and attach it to a block.
    /// </summary>
    public bool IsOlderThan(DateTimeOffset now, TimeSpan grace) => now - CreatedAt >= grace;
}

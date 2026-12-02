namespace Media.Domain.Assets;

/// <summary>
/// One stored image. Immutable: replacing an image creates a new asset and the owning context re-points its
/// reference, so a copied Blueprint can share an asset without either author changing it under the other.
/// <see cref="ClaimCount"/> counts the references other contexts hold; an asset nobody claims is swept away.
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

    public uint Version { get; private set; }

    public int ClaimCount { get; private set; }

    /// <summary>When the asset last had no references (its creation time for a new upload); null while claimed.</summary>
    public DateTimeOffset? UnclaimedSince { get; private set; }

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
            ClaimCount = 0,
            UnclaimedSince = now,
        };
    }

    public bool IsClaimed => ClaimCount > 0;

    public bool IsOwnedBy(Guid userId) => OwnerId == userId;

    public void Claim()
    {
        ClaimCount++;
        UnclaimedSince = null;
    }

    public void Release(DateTimeOffset now)
    {
        if (ClaimCount == 0)
        {
            throw new InvalidOperationException("The asset has no claim to release.");
        }

        ClaimCount--;
        if (ClaimCount == 0)
        {
            UnclaimedSince = now;
        }
    }

    /// <summary>True when nothing references the asset and it has been that way for longer than <paramref name="grace"/>.</summary>
    public bool IsSweepable(DateTimeOffset now, TimeSpan grace) =>
        !IsClaimed && UnclaimedSince is { } since && now - since >= grace;
}

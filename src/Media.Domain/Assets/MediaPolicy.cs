namespace Media.Domain.Assets;

public static class MediaPolicy
{
    /// <summary>The largest upload accepted, in bytes (a phone photo is typically 2-6 MB).</summary>
    public const long MaxUploadBytes = 10 * 1024 * 1024;

    /// <summary>
    /// The most pixels an uploaded image may have. A small file can decode to a huge bitmap (a decompression
    /// bomb), so the size is checked from the header before the pixels are decoded.
    /// </summary>
    public const long MaxPixels = 50_000_000;

    /// <summary>Every stored variant is encoded as WebP, whatever was uploaded.</summary>
    public const string StoredContentType = "image/webp";

    /// <summary>How long an upload may stay unclaimed before the sweep deletes it.</summary>
    public static readonly TimeSpan UnclaimedGrace = TimeSpan.FromHours(24);
}

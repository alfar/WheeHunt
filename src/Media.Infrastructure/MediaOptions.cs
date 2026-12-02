namespace Media.Infrastructure;

/// <summary>Bound from the "Media" configuration section (user-secrets locally, environment variables elsewhere).</summary>
public sealed class MediaOptions
{
    /// <summary>
    /// Base64 signing keys of at least 32 bytes each: Media:SigningKeys:0, Media:SigningKeys:1, and so on.
    /// The first signs, all verify, so a new key can go first while the old one stays for a while.
    /// Generate one with: openssl rand -base64 32
    /// </summary>
    public string[] SigningKeys { get; set; } = [];

    /// <summary>
    /// When no key is configured, development may use a random key that lasts until the process stops (signed
    /// addresses then stop working after a restart). Anywhere else a missing key stops the host.
    /// </summary>
    public bool AllowEphemeralKey { get; set; }

    /// <summary>Where the files are kept on disk. Defaults to a "media-data" folder next to the application.</summary>
    public string? StoragePath { get; set; }
}

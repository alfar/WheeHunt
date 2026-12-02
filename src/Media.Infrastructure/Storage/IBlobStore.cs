using Media.Domain.Assets;

namespace Media.Infrastructure.Storage;

/// <summary>Where the bytes live. Local disk first; object storage later without touching the database.</summary>
public interface IBlobStore
{
    Task WriteAsync(MediaId id, string variant, byte[] content, CancellationToken cancellationToken = default);

    /// <summary>Opens the stored bytes, or returns null if there are none.</summary>
    Task<Stream?> OpenReadAsync(MediaId id, string variant, CancellationToken cancellationToken = default);

    /// <summary>Deletes every variant of the asset. Deleting something that is not there is not an error.</summary>
    Task DeleteAsync(MediaId id, CancellationToken cancellationToken = default);
}

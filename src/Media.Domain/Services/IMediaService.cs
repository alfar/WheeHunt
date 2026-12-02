using Media.Domain.Assets;

namespace Media.Domain.Services;

/// <summary>
/// What other bounded contexts may ask of Media. These are internal calls, not HTTP endpoints, so a client can
/// never claim someone else's file: the calling context checks who is signed in and passes that user's id.
/// </summary>
public interface IMediaService
{
    /// <summary>
    /// Validates, re-encodes (dropping all metadata such as GPS) and stores an image. The new asset is unclaimed
    /// until a context claims it.
    /// </summary>
    Task<MediaAsset> UploadAsync(
        Guid ownerId, Stream content, MediaVisibility visibility, CancellationToken cancellationToken = default);

    Task<MediaAsset?> FindAsync(MediaId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that a context now references the asset. Pass <paramref name="mustBeOwnedBy"/> when attaching a
    /// fresh upload, so one author cannot attach another's file; pass null when a copy of a Blueprint shares an
    /// asset that already belongs to another author. A file the caller may not use looks like a missing one.
    /// </summary>
    Task ClaimAsync(MediaId id, Guid? mustBeOwnedBy = null, CancellationToken cancellationToken = default);

    /// <summary>Records that a reference was removed. The sweep deletes the asset once nothing references it.</summary>
    Task ReleaseAsync(MediaId id, CancellationToken cancellationToken = default);

    /// <summary>Deletes the owner's own asset, only while nothing references it.</summary>
    Task DeleteAsync(MediaId id, Guid ownerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The address to put in a response. For a private asset it is signed and short-lived, so call this only for
    /// an image the viewer may see right now.
    /// </summary>
    Task<string> GetUrlAsync(MediaId id, string variant, CancellationToken cancellationToken = default);

    /// <summary>Deletes assets nobody references for longer than <paramref name="grace"/>; returns how many.</summary>
    Task<int> SweepAsync(TimeSpan grace, CancellationToken cancellationToken = default);
}

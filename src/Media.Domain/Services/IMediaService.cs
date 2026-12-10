using Media.Domain.Assets;

namespace Media.Domain.Services;

/// <summary>
/// What other bounded contexts may ask of Media. These are internal calls, not HTTP endpoints. The calling
/// context checks who is signed in and passes that user's id. Other contexts store only an asset's id; there is no
/// claim or release, because the sweep asks <see cref="IMediaReferences"/> what is still in use.
/// </summary>
public interface IMediaService
{
    /// <summary>
    /// Validates, re-encodes (dropping all metadata such as GPS) and stores an image. Until something refers to it,
    /// the sweep deletes it after a grace period.
    /// </summary>
    Task<MediaAsset> UploadAsync(
        Guid ownerId, Stream content, MediaVisibility visibility, CancellationToken cancellationToken = default);

    Task<MediaAsset?> FindAsync(MediaId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns those of <paramref name="ids"/> that exist and are <see cref="MediaVisibility.Public"/>. A context that
    /// stores shareable content (a Blueprint) uses it to refuse anything private, so a personal photo can never end
    /// up in content that others may copy. Public images may be used by anyone, whoever uploaded them.
    /// </summary>
    Task<IReadOnlySet<Guid>> FilterPublicAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns those of <paramref name="ids"/> that exist and that <paramref name="userId"/> may put in their own private
    /// content (a Hunt): every public image, and the user's own private ones. Someone else's private image is left out,
    /// like a missing one.
    /// </summary>
    Task<IReadOnlySet<Guid>> FilterUsableAsync(
        IReadOnlyCollection<Guid> ids, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Deletes the owner's own asset, only while nothing refers to it.</summary>
    Task DeleteAsync(MediaId id, Guid ownerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The address to put in a response. For a private asset it is signed and short-lived, so call this only for
    /// an image the viewer may see right now. Throws if the asset does not exist.
    /// </summary>
    Task<string> GetUrlAsync(MediaId id, string variant, CancellationToken cancellationToken = default);

    /// <summary>
    /// The same for several assets with one database query, for a response that may hold many images. An asset that
    /// no longer exists is left out of the result instead of failing the whole response.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUrlsAsync(
        IReadOnlyCollection<Guid> ids, string variant, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes assets older than <paramref name="grace"/> that nothing refers to; returns how many. The reference is
    /// checked again just before each delete, so an image attached while the sweep runs survives.
    /// </summary>
    Task<int> SweepAsync(TimeSpan grace, CancellationToken cancellationToken = default);
}

namespace Media.Domain.Assets;

/// <summary>
/// Visibility is deliberately coarse. Who may see a private file at a given moment depends on state that Media does
/// not know (a Hunt, a Session), so the context that does know hands out a signed URL instead.
/// </summary>
public enum MediaVisibility
{
    /// <summary>Anyone who has the address may fetch it (for example an author's avatar).</summary>
    Public,

    /// <summary>Only the owner, or a request carrying a valid signature (see <c>MediaUrlSigner</c>).</summary>
    Private,
}

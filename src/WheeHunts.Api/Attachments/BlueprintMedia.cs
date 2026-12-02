using System.Text.Json;
using Media.Domain.Services;
using WheeHunts.Domain;
using WheeHunts.Domain.Puzzles;

namespace WheeHunts.Api.Attachments;

public static class BlueprintMedia
{
    /// <summary>
    /// Checks the images a new block document refers to. A Blueprint is shareable content (others may copy it), so
    /// it may only use images that exist and are <b>public</b>; a private image, such as a personal photo, is refused.
    /// Whoever uploaded a public image, anyone may use it, which is what lets a copy keep the original's images.
    /// A private image and a missing one get the same error, so ids cannot be probed.
    /// Private images belong to a Hunt (design document, section 3.1), not to a Blueprint.
    /// </summary>
    public static async Task EnsurePublicAsync(JsonElement newDocument, IMediaService media, CancellationToken cancellationToken)
    {
        var wanted = MediaReferences.In(newDocument);
        if (wanted.Count == 0)
        {
            return;
        }

        var allowed = await media.FilterPublicAsync(wanted, cancellationToken);
        if (wanted.FirstOrDefault(id => !allowed.Contains(id)) is var refused && refused != Guid.Empty)
        {
            throw new DomainException(
                "blueprint.media.unavailable", "That image does not exist or is not public.",
                new Dictionary<string, object?> { ["id"] = refused });
        }
    }
}

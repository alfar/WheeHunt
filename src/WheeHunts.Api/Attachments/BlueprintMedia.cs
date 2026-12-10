using System.Text.Json;
using Media.Domain.Services;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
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
    public static Task EnsurePublicAsync(JsonElement newDocument, IMediaService media, CancellationToken cancellationToken) =>
        EnsureAsync(newDocument, (ids, ct) => media.FilterPublicAsync(ids, ct), cancellationToken);

    /// <summary>
    /// The same check for a Hunt, which is private to its author: an image may be public, or a private one that the
    /// author uploaded. Someone else's private image is refused with the same error as a missing one.
    /// </summary>
    public static Task EnsureUsableAsync(
        JsonElement newDocument, Guid authorId, IMediaService media, CancellationToken cancellationToken) =>
        EnsureAsync(newDocument, (ids, ct) => media.FilterUsableAsync(ids, authorId, ct), cancellationToken);

    /// <summary>The check that fits the kind of plan: a Blueprint is shareable (public images only), a Hunt is private.</summary>
    public static Task EnsureAsync(
        Plan plan, JsonElement newDocument, IMediaService media, CancellationToken cancellationToken) =>
        plan is Blueprint
            ? EnsurePublicAsync(newDocument, media, cancellationToken)
            : EnsureUsableAsync(newDocument, plan.OwnerId, media, cancellationToken);

    private static async Task EnsureAsync(
        JsonElement newDocument,
        Func<IReadOnlyCollection<Guid>, CancellationToken, Task<IReadOnlySet<Guid>>> filter,
        CancellationToken cancellationToken)
    {
        var wanted = MediaReferences.In(newDocument);
        if (wanted.Count == 0)
        {
            return;
        }

        var allowed = await filter(wanted, cancellationToken);
        if (wanted.FirstOrDefault(id => !allowed.Contains(id)) is var refused && refused != Guid.Empty)
        {
            throw new DomainException(
                "blueprint.media.unavailable", "That image does not exist or is not available to you.",
                new Dictionary<string, object?> { ["id"] = refused });
        }
    }
}

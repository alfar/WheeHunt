namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A reusable fragment of a hunt: some scenes with the items, roles and rules they need. It is lifted from a hunt
/// or built on its own, and copied into hunts. It holds no private photos, and it is never checked for
/// completeness, so an image block may be left empty (the hunt it is added to reports it).
/// </summary>
public sealed class Blueprint : Plan
{
    // Required by EF Core.
    private Blueprint() { }

    private Blueprint(Guid id, Guid ownerId, DateTimeOffset now)
        : base(id, ownerId, now)
    {
    }

    public static Blueprint Create(
        Guid ownerId, string title, string? description, string? language, DateTimeOffset now)
    {
        var blueprint = new Blueprint(Guid.CreateVersion7(), ownerId, now);
        blueprint.SetDetails(title, description, language);
        return blueprint;
    }
}

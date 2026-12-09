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

    /// <summary>The scene the rest of a hunt leads into (a hint for the author after adding it). Optional.</summary>
    public Guid? EntrySceneId { get; private set; }

    /// <summary>The scene that leads on to the rest of a hunt. Optional.</summary>
    public Guid? ExitSceneId { get; private set; }

    public static Blueprint Create(
        Guid ownerId, string title, string? description, string? language, DateTimeOffset now)
    {
        var blueprint = new Blueprint(Guid.CreateVersion7(), ownerId, now);
        blueprint.SetDetails(title, description, language);
        return blueprint;
    }

    /// <summary>
    /// Marks the scenes that connect this fragment to a hunt. After adding it, the editor tells the author to connect
    /// them. Both are optional (null clears one), and they must be scenes of this blueprint.
    /// </summary>
    public void SetEntryAndExit(Guid? entrySceneId, Guid? exitSceneId, DateTimeOffset now)
    {
        foreach (var id in new[] { entrySceneId, exitSceneId }.OfType<Guid>())
        {
            if (Scenes.All(s => s.Id != id))
            {
                throw new DomainException("scene.not-found", "Scene not found in this blueprint.");
            }
        }

        EntrySceneId = entrySceneId;
        ExitSceneId = exitSceneId;
        Touch(now);
    }
}

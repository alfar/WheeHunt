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

    private readonly List<BlueprintMaterial> _materials = [];

    /// <summary>
    /// Whether every author may list, read, add and merge this blueprint (never change it). The owner publishes and
    /// unpublishes it with <see cref="SetPublic"/>. Copies already made are not affected when it is unpublished.
    /// </summary>
    public bool IsPublic { get; private set; }

    public int? AgeMin { get; private set; }

    public int? AgeMax { get; private set; }

    public int? PrepMinutes { get; private set; }

    public bool Reusable { get; private set; }

    public string? Yields { get; private set; }

    /// <summary>The materials and tools it needs (one row each).</summary>
    public IReadOnlyList<BlueprintMaterial> Materials => _materials;

    /// <summary>What the blueprint says about itself (age, prep time, materials, what it yields). Null when it says nothing.</summary>
    public BlueprintDetails? Details
    {
        get
        {
            var details = new BlueprintDetails(
                AgeMin, AgeMax, PrepMinutes, Reusable, Yields, _materials.Select(m => m.ToRequirement()).ToList());
            return details.IsEmpty ? null : details;
        }
    }

    /// <summary>Makes the blueprint visible to every author, or private again.</summary>
    public void SetPublic(bool isPublic, DateTimeOffset now)
    {
        IsPublic = isPublic;
        Touch(now);
    }

    /// <summary>
    /// Replaces the details (null clears them). The material ids are the host's to check against the catalogue; their kind
    /// comes from it.
    /// </summary>
    public void SetDetails(BlueprintDetails? details, DateTimeOffset now)
    {
        var valid = (details ?? new BlueprintDetails(null, null, null, false, null, [])).Validated();
        AgeMin = valid.AgeMin;
        AgeMax = valid.AgeMax;
        PrepMinutes = valid.PrepMinutes;
        Reusable = valid.Reusable;
        Yields = valid.Yields;
        _materials.Clear();
        _materials.AddRange(valid.Materials.Select(m => new BlueprintMaterial(m)));
        Touch(now);
    }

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

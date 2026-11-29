namespace WheeHunts.Domain.Blueprints;

/// <summary>A location or situation in the story.</summary>
public sealed class Scene
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 4000;
    public const int MaxPlaceLength = 200;

    // Required by EF Core.
    private Scene() { }

    internal Scene(Guid id, string title, string? description, SceneMedium medium, string? place)
    {
        Id = id;
        Update(title, description, medium, place);
    }

    public Guid Id { get; private set; }

    /// <summary>Author-facing title, free text in any language.</summary>
    public string Title { get; private set; } = null!;

    public string? Description { get; private set; }

    public SceneMedium Medium { get; private set; }

    /// <summary>Optional real-world place label ("the hallway", "behind the piano").</summary>
    public string? Place { get; private set; }

    /// <summary>The layout as JSON (an array of content blocks), already validated. Stored as jsonb.</summary>
    public string BlocksJson { get; private set; } = "[]";

    /// <summary>
    /// The scene's layout, top to bottom. Titles and descriptions are for authors; what players see comes
    /// from these blocks only.
    /// </summary>
    public IReadOnlyList<ContentBlock> Blocks => BlockParser.Parse(BlocksJson);

    internal void SetBlocks(string validatedJson) => BlocksJson = validatedJson;

    /// <summary>
    /// Content for the parent only (setup manual, run book, reset checklist), as JSON, already validated.
    /// Stored as jsonb. It is never part of what a player is shown.
    /// </summary>
    public string SetupBlocksJson { get; private set; } = "[]";

    public IReadOnlyList<SetupBlock> SetupBlocks => SetupBlockParser.Parse(SetupBlocksJson);

    internal void SetSetupBlocks(string validatedJson) => SetupBlocksJson = validatedJson;

    internal void Update(string title, string? description, SceneMedium medium, string? place)
    {
        Title = Guard.Required(title, MaxTitleLength, "scene.title");
        Description = Guard.Optional(description, MaxDescriptionLength, "scene.description");
        Place = Guard.Optional(place, MaxPlaceLength, "scene.place");

        if (!Enum.IsDefined(medium))
        {
            throw new DomainException("scene.medium.invalid", "Unknown scene medium.");
        }

        Medium = medium;
    }
}

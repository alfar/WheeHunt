using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Play;

// What the player app is given. Nothing author-facing and no answers: titles and notes stay behind, and a
// block only carries what its puzzle type chooses to show.

public sealed record CharacterView(string Id, string Name);

public sealed record ItemStack(string Item, int Count);

/// <summary>
/// A drawn block. <see cref="Content"/> is whatever the puzzle type shows for it. A container holds the blocks that
/// are visible to this phone in <see cref="Children"/>, by area; a hidden child is simply not there.
/// </summary>
public sealed record BlockView(
    string Id,
    string Type,
    bool Interactive,
    bool Solved,
    JsonObject Content,
    IReadOnlyDictionary<string, IReadOnlyList<BlockView>> Children)
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<BlockView>> NoChildren =
        new Dictionary<string, IReadOnlyList<BlockView>>();
}

public sealed record SceneView(string Id, IReadOnlyList<BlockView> Blocks);

public sealed record JournalEntryView(int Seq, string Kind, string? Content, int? Seconds, DateTimeOffset At);

/// <summary>
/// The whole picture for one phone: the Character it plays, where that Character is, what is carried and lying
/// there, and what has been revealed. A phone polls this; it is cheap to compare because it is a plain value.
/// </summary>
public sealed record PlayerView(
    Guid SessionId,
    SessionStatus Status,
    long Version,
    string Title,
    CharacterView? Character,
    IReadOnlyList<CharacterView> Characters,
    SceneView? Scene,
    IReadOnlyList<ItemStack> Inventory,
    IReadOnlyList<ItemStack> SceneItems,
    IReadOnlyList<JournalEntryView> Journal);

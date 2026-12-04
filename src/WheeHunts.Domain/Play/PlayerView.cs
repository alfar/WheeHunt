using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Play;

// What the player app is given. Nothing author-facing and no answers: titles and notes stay behind, and a
// block only carries what its puzzle type chooses to show.

public sealed record CharacterView(string Id, string Name);

/// <summary>
/// A pile of one item. <see cref="Item"/> is the id rules use; the rest is what the Blueprint defines for it (the id
/// stands in for the name when it defines nothing). <see cref="Icon"/> is a flattened image reference like the ones
/// in blocks: the host swaps its <c>mediaId</c> for an address.
/// </summary>
public sealed record ItemStack(string Item, int Count, string Name, string? Description, JsonObject? Icon);

/// <summary>What one phone's Character knows about the game right now: what the status blocks show.</summary>
public sealed record SessionFacts(
    CharacterView? Character,
    IReadOnlyList<CharacterView> Characters,
    IReadOnlyList<CharacterView> SwitchableCharacters,
    IReadOnlyList<ItemStack> Inventory,
    IReadOnlyList<ItemStack> SceneItems)
{
    public static readonly SessionFacts None = new(null, [], [], [], []);
}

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
    // The roles a phone with no role may pick: the ones that do not start in a Scene. A phone with a role ignores this.
    IReadOnlyList<CharacterView> Characters,
    SceneView? Scene,
    IReadOnlyList<ItemStack> Inventory,
    IReadOnlyList<ItemStack> SceneItems,
    IReadOnlyList<JournalEntryView> Journal);

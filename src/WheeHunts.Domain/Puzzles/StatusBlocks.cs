using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// Blocks that show the state of the game for the phone looking at them: who it plays, who it could play, what it
/// carries, what lies in the scene. Display types without settings. Where they sit, and when they show
/// (<c>visibleWhen</c>), is up to the author like any other block. They never take attempts.
/// </summary>
internal abstract class StatusBlock : IBlockType
{
    public abstract string Id { get; }

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path) => Obj.Of(config, path).Finish();

    // Without facts (a preview, a test) a status block shows nothing.
    public JsonObject View(JsonElement config, BlockStatus status) => View(config, status, SessionFacts.None);

    public abstract JsonObject View(JsonElement config, BlockStatus status, SessionFacts facts);

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");

    protected static JsonObject Character(CharacterView c) => new() { ["id"] = c.Id, ["name"] = c.Name };

    /// <summary>Each stack with what the player needs to draw it. The icon is copied: a node has one parent only.</summary>
    protected static JsonArray Stacks(IReadOnlyList<ItemStack> stacks) =>
        new(stacks.Select(s => (JsonNode)new JsonObject
        {
            ["item"] = s.Item,
            ["count"] = s.Count,
            ["name"] = s.Name,
            ["description"] = s.Description,
            ["icon"] = s.Icon?.DeepClone(),
        }).ToArray());
}

/// <summary>"You are playing the Knight."</summary>
internal sealed class CurrentCharacterBlock : StatusBlock
{
    public override string Id => "current-character";

    public override JsonObject View(JsonElement config, BlockStatus status, SessionFacts facts) =>
        new() { ["character"] = facts.Character is { } c ? Character(c) : null };
}

/// <summary>
/// Lets the phone take another role. Lists only the roles that are in the same scene as the phone's own, because
/// taking a role that is elsewhere would move the phone (the server refuses it too), and marks the one taken.
/// </summary>
internal sealed class CharacterPickerBlock : StatusBlock
{
    public override string Id => "character-picker";

    public override JsonObject View(JsonElement config, BlockStatus status, SessionFacts facts) => new()
    {
        ["currentId"] = facts.Character?.Id,
        ["characters"] = new JsonArray(facts.SwitchableCharacters.Select(c => (JsonNode)Character(c)).ToArray()),
    };
}

/// <summary>What the Character carries, with a way to put each thing down.</summary>
internal sealed class InventoryBlock : StatusBlock
{
    public override string Id => "inventory";

    public override JsonObject View(JsonElement config, BlockStatus status, SessionFacts facts) =>
        new() { ["items"] = Stacks(facts.Inventory) };
}

/// <summary>What lies in the scene the Character is in, with a way to pick each thing up.</summary>
internal sealed class RoomItemsBlock : StatusBlock
{
    public override string Id => "room-items";

    public override JsonObject View(JsonElement config, BlockStatus status, SessionFacts facts) =>
        new() { ["items"] = Stacks(facts.SceneItems) };
}

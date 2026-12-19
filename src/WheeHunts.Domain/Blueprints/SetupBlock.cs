using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// Which of the parent's documents a setup block goes into (design document, section 7): the setup manual
/// (ordered by physical work), the run book (ordered by game flow, with the rescue ladder), the reset checklist, or the
/// sheets to print and hand to the children (a code chart, a map). A handout is still parent-side data: it never reaches a phone.
/// </summary>
public static class SetupSections
{
    public const string Setup = "setup";
    public const string Runbook = "runbook";
    public const string Reset = "reset";
    public const string Handout = "handout";

    public static IReadOnlyList<string> All { get; } = [Setup, Runbook, Reset, Handout];
}

/// <summary>
/// One piece of content for the parent, never for the players: a step in the setup manual, a line in the run
/// book or an item on the reset checklist. A Scene keeps these apart from its player-facing blocks, so nothing
/// here can reach a phone. Static text and images are allowed, and in the handout section the generated sheets
/// (the pieces of a QR code, a chess board, a code) and a <c>columns</c> block to set them side by side; there is
/// nothing to play and no State to evaluate a condition against. <see cref="Children"/> are the blocks inside a
/// <c>columns</c> block, by area (<c>left</c>, <c>right</c>); every other block has none.
/// </summary>
public sealed record SetupBlock(
    string Id, string Section, string Type, JsonElement Config, IReadOnlyDictionary<string, IReadOnlyList<SetupBlock>> Children)
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<SetupBlock>> NoChildren =
        new Dictionary<string, IReadOnlyList<SetupBlock>>();

    public SetupBlock(string id, string section, string type, JsonElement config)
        : this(id, section, type, config, NoChildren)
    {
    }

    /// <summary>This block and every block inside it, depth first, in layout order.</summary>
    public IEnumerable<SetupBlock> SelfAndDescendants() =>
        new[] { this }.Concat(Children.Values.SelectMany(area => area.SelectMany(child => child.SelfAndDescendants())));
}

public static class SetupBlockExtensions
{
    /// <summary>Every block of a list, containers and the blocks inside them, depth first.</summary>
    public static IEnumerable<SetupBlock> Flatten(this IEnumerable<SetupBlock> blocks) => blocks.SelectMany(b => b.SelfAndDescendants());
}

public static class SetupBlockParser
{
    /// <summary>The most blocks in one scene, counting the blocks inside a columns block.</summary>
    public const int MaxBlocksPerScene = 100;

    /// <summary>The block types a parent document can hold.</summary>
    public static IReadOnlyList<string> AllowedTypes { get; } = ["text", "image", "columns", QrPieces.Type, .. HandoutTypes.All.Select(h => h.Type)];

    private const string Columns = "columns";

    public static IReadOnlyList<SetupBlock> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<SetupBlock> Parse(JsonElement array, string path = "$") =>
        ParseList(array, path, null, new Totals());

    // The count and the ids seen are shared by the whole tree: an id is unique within the scene, wherever the block sits.
    private sealed class Totals
    {
        public int Blocks;
        public readonly HashSet<string> Ids = new(StringComparer.Ordinal);
    }

    /// <summary>The blocks as the JSON document stored on the Scene.</summary>
    public static string ToJson(IEnumerable<SetupBlock> blocks) => ToArray(blocks).ToJsonString();

    private static JsonArray ToArray(IEnumerable<SetupBlock> blocks)
    {
        var array = new JsonArray();
        foreach (var b in blocks)
        {
            var node = new JsonObject
            {
                ["id"] = b.Id,
                ["section"] = b.Section,
                ["type"] = b.Type,
                ["config"] = JsonNode.Parse(b.Config.GetRawText()),
            };
            if (b.Children.Count > 0)
            {
                var children = new JsonObject();
                foreach (var (area, list) in b.Children)
                {
                    children[area] = ToArray(list);
                }

                node["children"] = children;
            }

            array.Add(node);
        }

        return array;
    }

    private static List<SetupBlock> ParseList(JsonElement array, string path, SetupBlock? parent, Totals totals)
    {
        var items = Obj.Array(array, path);
        var blocks = new List<SetupBlock>();
        for (var i = 0; i < items.Count; i++)
        {
            blocks.Add(ParseBlock(items[i], $"{path}[{i}]", parent, totals));
        }

        return blocks;
    }

    private static SetupBlock ParseBlock(JsonElement element, string path, SetupBlock? parent, Totals totals)
    {
        if (++totals.Blocks > MaxBlocksPerScene)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxBlocksPerScene} setup blocks per scene, including the ones inside other blocks.");
        }

        var o = Obj.Of(element, path);
        var id = o.String("id");
        if (!Identifiers.IsValid(id))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.id", "Use letters, digits, '-' and '_' (at most 64).");
        }

        if (!totals.Ids.Add(id))
        {
            throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"Setup block id '{id}' is used twice.");
        }

        var section = o.String("section");
        if (!SetupSections.All.Contains(section))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.section", $"Use one of: {string.Join(", ", SetupSections.All)}.");
        }

        if (parent is not null && section != parent.Section)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.section", $"A block inside another block is in the same section ({parent.Section}).");
        }

        var typeName = o.String("type");
        var handout = HandoutTypes.Find(typeName);
        var type = typeName == QrPieces.Type || handout is not null ? null : BlockTypes.Find(typeName)
            ?? throw new RuleParseException("rules.unknown-type", $"{path}.type", $"Unknown block type '{typeName}'.");
        if (!AllowedTypes.Contains(typeName))
        {
            throw new RuleParseException("rules.not-allowed", $"{path}.type", $"Setup blocks can only be: {string.Join(", ", AllowedTypes)}.");
        }

        // The pieces of a QR code, a chess diagram, a code and the columns that hold them are sheets to hand out, so they only make sense there.
        var handoutOnly = type is null || typeName == Columns;
        if (handoutOnly && section != SetupSections.Handout)
        {
            throw new RuleParseException("rules.not-allowed", $"{path}.section", $"A {typeName} block belongs in the {SetupSections.Handout} section.");
        }

        if (parent is not null && typeName == Columns)
        {
            throw new RuleParseException("rules.not-allowed", $"{path}.type", "Columns do not nest.");
        }

        var config = o.Required("config");
        if (handout is not null)
        {
            handout.Validate(config, $"{path}.config");
        }
        else if (type is null)
        {
            QrPieces.Validate(config, $"{path}.config");
        }
        else
        {
            type.ValidateConfig(config, $"{path}.config");
        }

        var block = new SetupBlock(id, section, typeName, config.Clone());
        var children = SetupBlock.NoChildren;
        if (o.Get("children") is { } childrenElement)
        {
            if (type is null || type.Areas.Count == 0)
            {
                throw new RuleParseException("rules.not-allowed", $"{path}.children", $"A '{typeName}' block cannot hold other blocks.");
            }

            var byArea = new Dictionary<string, IReadOnlyList<SetupBlock>>(StringComparer.Ordinal);
            foreach (var area in Obj.Of(childrenElement, $"{path}.children").Properties())
            {
                if (!type.Areas.Contains(area.Name))
                {
                    throw new RuleParseException("rules.invalid-value", $"{path}.children.{area.Name}", $"Unknown area '{area.Name}'. Use one of: {string.Join(", ", type.Areas)}.");
                }

                byArea[area.Name] = ParseList(area.Value, $"{path}.children.{area.Name}", block, totals);
            }

            children = byArea;
        }

        // A "visibleWhen" is an unknown property here and is rejected by Finish: nothing is evaluated for a parent.
        o.Finish();
        return block with { Children = children };
    }
}

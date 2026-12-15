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
/// here can reach a phone. Only static text and images are allowed, and in the handout section the pieces of a QR
/// code (<see cref="QrPieces"/>); there is nothing to play and no State to evaluate a condition against.
/// </summary>
public sealed record SetupBlock(string Id, string Section, string Type, JsonElement Config);

public static class SetupBlockParser
{
    public const int MaxBlocksPerScene = 100;

    /// <summary>The block types a parent document can hold.</summary>
    public static IReadOnlyList<string> AllowedTypes { get; } = ["text", "image", QrPieces.Type];

    public static IReadOnlyList<SetupBlock> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<SetupBlock> Parse(JsonElement array, string path = "$")
    {
        var items = Obj.Array(array, path);
        if (items.Count > MaxBlocksPerScene)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxBlocksPerScene} setup blocks per scene.");
        }

        var blocks = new List<SetupBlock>();
        for (var i = 0; i < items.Count; i++)
        {
            var block = ParseBlock(items[i], $"{path}[{i}]");
            if (blocks.Any(b => b.Id == block.Id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}[{i}].id", $"Setup block id '{block.Id}' is used twice.");
            }

            blocks.Add(block);
        }

        return blocks;
    }

    /// <summary>The blocks as the JSON document stored on the Scene.</summary>
    public static string ToJson(IEnumerable<SetupBlock> blocks)
    {
        var array = new JsonArray();
        foreach (var b in blocks)
        {
            array.Add(new JsonObject
            {
                ["id"] = b.Id,
                ["section"] = b.Section,
                ["type"] = b.Type,
                ["config"] = JsonNode.Parse(b.Config.GetRawText()),
            });
        }

        return array.ToJsonString();
    }

    private static SetupBlock ParseBlock(JsonElement element, string path)
    {
        var o = Obj.Of(element, path);
        var id = o.String("id");
        if (!Identifiers.IsValid(id))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.id", "Use letters, digits, '-' and '_' (at most 64).");
        }

        var section = o.String("section");
        if (!SetupSections.All.Contains(section))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.section", $"Use one of: {string.Join(", ", SetupSections.All)}.");
        }

        var typeName = o.String("type");
        var type = typeName == QrPieces.Type ? null : BlockTypes.Find(typeName)
            ?? throw new RuleParseException("rules.unknown-type", $"{path}.type", $"Unknown block type '{typeName}'.");
        if (!AllowedTypes.Contains(typeName))
        {
            throw new RuleParseException("rules.not-allowed", $"{path}.type", $"Setup blocks can only be: {string.Join(", ", AllowedTypes)}.");
        }

        var config = o.Required("config");
        if (type is null)
        {
            // The pieces of a QR code are a sheet to hand out, so they only make sense there.
            if (section != SetupSections.Handout)
            {
                throw new RuleParseException("rules.not-allowed", $"{path}.section", $"A {QrPieces.Type} block belongs in the {SetupSections.Handout} section.");
            }

            QrPieces.Validate(config, $"{path}.config");
        }
        else
        {
            type.ValidateConfig(config, $"{path}.config");
        }

        // A "visibleWhen" is an unknown property here and is rejected by Finish: nothing is evaluated for a parent.
        o.Finish();
        return new SetupBlock(id, section, typeName, config.Clone());
    }
}

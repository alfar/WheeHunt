using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// One piece of a Scene's layout: a puzzle-type instance. Text and images are display types, a code word is
/// an interactive one; the layout is simply the order of the blocks. <see cref="VisibleWhen"/> hides the
/// block until a condition holds. A container type (<c>box</c>, <c>columns</c>) holds more blocks in
/// <see cref="Children"/>, grouped by the named areas of its type; every other block has none. A hidden container
/// hides everything inside it.
/// </summary>
public sealed record ContentBlock(
    string Id,
    string Type,
    JsonElement Config,
    Condition? VisibleWhen,
    IReadOnlyDictionary<string, IReadOnlyList<ContentBlock>> Children)
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<ContentBlock>> NoChildren =
        new Dictionary<string, IReadOnlyList<ContentBlock>>();

    /// <summary>This block and every block inside it, depth first, in layout order.</summary>
    public IEnumerable<ContentBlock> SelfAndDescendants()
    {
        yield return this;
        foreach (var area in Children.Values)
        {
            foreach (var child in area)
            {
                foreach (var block in child.SelfAndDescendants())
                {
                    yield return block;
                }
            }
        }
    }
}

public static class ContentBlockExtensions
{
    /// <summary>Like <see cref="Flatten"/>, with the JSON path of each block (<c>$[0].children.left[1]</c>), for error messages.</summary>
    public static IEnumerable<(ContentBlock Block, string Path)> FlattenWithPath(this IReadOnlyList<ContentBlock> blocks, string path = "$")
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            var here = $"{path}[{i}]";
            yield return (blocks[i], here);
            foreach (var (area, children) in blocks[i].Children)
            {
                foreach (var nested in children.FlattenWithPath($"{here}.children.{area}"))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Every block of a layout, containers and the blocks inside them, depth first.</summary>
    public static IEnumerable<ContentBlock> Flatten(this IEnumerable<ContentBlock> blocks) =>
        blocks.SelectMany(b => b.SelfAndDescendants());
}

public static class Identifiers
{
    public const int MaxLength = 64;

    /// <summary>Ids chosen by authors (blocks, characters). No "/" because state keys use it as a separator.</summary>
    public static bool IsValid(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= MaxLength && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}

public static class BlockParser
{
    /// <summary>The most blocks in one scene, counting the blocks inside containers.</summary>
    public const int MaxBlocksPerScene = 50;

    /// <summary>The most levels of containers: a top-level block is level 1, a block inside it level 2.</summary>
    public const int MaxDepth = 3;

    public static IReadOnlyList<ContentBlock> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<ContentBlock> Parse(JsonElement array, string path = "$") =>
        ParseList(array, path, 1, new Totals());

    // The count and the ids seen are shared by the whole tree, so a limit or a duplicate is found wherever it sits.
    private sealed class Totals
    {
        public int Blocks;
        public readonly HashSet<string> Ids = new(StringComparer.Ordinal);
    }

    private static IReadOnlyList<ContentBlock> ParseList(JsonElement array, string path, int depth, Totals totals)
    {
        var items = Obj.Array(array, path);
        var blocks = new List<ContentBlock>();
        for (var i = 0; i < items.Count; i++)
        {
            blocks.Add(ParseBlock(items[i], $"{path}[{i}]", depth, totals));
        }

        return blocks;
    }

    private static ContentBlock ParseBlock(JsonElement element, string path, int depth, Totals totals)
    {
        if (++totals.Blocks > MaxBlocksPerScene)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxBlocksPerScene} blocks per scene, including the ones inside other blocks.");
        }

        var o = Obj.Of(element, path);
        var id = o.String("id");
        if (!Identifiers.IsValid(id))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.id", "Use letters, digits, '-' and '_' (at most 64).");
        }

        if (!totals.Ids.Add(id))
        {
            throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"Block id '{id}' is used twice.");
        }

        var typeName = o.String("type");
        var type = BlockTypes.Find(typeName)
            ?? throw new RuleParseException("rules.unknown-type", $"{path}.type", $"Unknown block type '{typeName}'. Known: {string.Join(", ", BlockTypes.Ids)}.");

        var config = o.Required("config");
        type.ValidateConfig(config, $"{path}.config");

        var visibleWhen = o.Get("visibleWhen") is { } when ? RuleParser.ParseCondition(when, $"{path}.visibleWhen") : null;
        var children = o.Get("children") is { } childrenElement
            ? ParseChildren(childrenElement, $"{path}.children", type, depth, totals)
            : ContentBlock.NoChildren;
        o.Finish();
        return new ContentBlock(id, typeName, config.Clone(), visibleWhen, children);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<ContentBlock>> ParseChildren(
        JsonElement element, string path, IBlockType parent, int depth, Totals totals)
    {
        var areas = Obj.Of(element, path);
        var children = new Dictionary<string, IReadOnlyList<ContentBlock>>(StringComparer.Ordinal);
        foreach (var area in areas.Properties())
        {
            var areaPath = $"{path}.{area.Name}";
            if (!parent.Areas.Contains(area.Name))
            {
                throw new RuleParseException(
                    parent.Areas.Count == 0 ? "rules.not-allowed" : "rules.invalid-value",
                    areaPath,
                    parent.Areas.Count == 0
                        ? $"A '{parent.Id}' block cannot hold other blocks."
                        : $"Unknown area '{area.Name}'. Use one of: {string.Join(", ", parent.Areas)}.");
            }

            if (depth >= MaxDepth && area.Value is { ValueKind: JsonValueKind.Array } nested && nested.GetArrayLength() > 0)
            {
                throw new RuleParseException("rules.invalid-value", areaPath, $"Blocks can be nested at most {MaxDepth} levels deep.");
            }

            var list = ParseList(area.Value, areaPath, depth + 1, totals);
            for (var i = 0; i < list.Count; i++)
            {
                if (!parent.AllowsChild(BlockTypes.Find(list[i].Type)!))
                {
                    throw new RuleParseException("rules.not-allowed", $"{areaPath}[{i}].type", $"A '{parent.Id}' block cannot hold a '{list[i].Type}' block.");
                }
            }

            children[area.Name] = list;
        }

        return children;
    }
}

/// <summary>
/// A role a player can take. Names are shown to players; attributes are for rules. A role with a
/// <see cref="StartScene"/> (the id of a Scene) is in that Scene when the game starts, and so cannot be picked at the
/// start: players reach it in play, from a character picker in the same Scene.
/// </summary>
public sealed record CharacterDefinition(
    string Id, string Name, IReadOnlyDictionary<string, JsonElement> Attributes, string? StartScene = null);

public static class CharacterParser
{
    public const int MaxCharacters = 20;
    public const int MaxNameLength = 50;

    public static IReadOnlyList<CharacterDefinition> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<CharacterDefinition> Parse(JsonElement array, string path = "$")
    {
        var items = Obj.Array(array, path);
        if (items.Count > MaxCharacters)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxCharacters} characters.");
        }

        var characters = new List<CharacterDefinition>();
        for (var i = 0; i < items.Count; i++)
        {
            var p = $"{path}[{i}]";
            var o = Obj.Of(items[i], p);
            var id = o.String("id");
            if (!Identifiers.IsValid(id))
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.id", "Use letters, digits, '-' and '_' (at most 64).");
            }

            var name = o.String("name").Trim();
            if (name.Length > MaxNameLength)
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.name", $"At most {MaxNameLength} characters.");
            }

            var attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (o.Get("attributes") is { } attrs)
            {
                foreach (var a in Obj.Of(attrs, $"{p}.attributes").Properties()) attributes[a.Name] = a.Value.Clone();
            }

            var startScene = o.OptionalString("startScene");
            if (startScene is not null && !Guid.TryParseExact(startScene, "D", out _))
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.startScene", "Expected the id of a scene.");
            }

            o.Finish();
            if (characters.Any(c => c.Id == id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{p}.id", $"Character id '{id}' is used twice.");
            }

            characters.Add(new CharacterDefinition(id, name, attributes, startScene));
        }

        return characters;
    }

    /// <summary>
    /// True when players need the implicit default role (<c>team</c>): the plan has no roles, or every role starts in a
    /// Scene so none can be picked at the start. The default role is who a phone plays until it swaps to a real role.
    /// </summary>
    public static bool NeedsDefaultRole(IReadOnlyList<CharacterDefinition> characters) =>
        characters.Count == 0 || characters.All(c => c.StartScene is not null);

    /// <summary>Writes roles back as the JSON the parser reads.</summary>
    public static string ToJson(IEnumerable<CharacterDefinition> characters) =>
        new JsonArray(characters.Select(c =>
        {
            var node = new JsonObject { ["id"] = c.Id, ["name"] = c.Name };
            if (c.Attributes.Count > 0)
            {
                node["attributes"] = new JsonObject(c.Attributes.Select(a => KeyValuePair.Create(a.Key, JsonNode.Parse(a.Value.GetRawText()))));
            }

            if (c.StartScene is not null) node["startScene"] = c.StartScene;
            return (JsonNode)node;
        }).ToArray()).ToJsonString();
}

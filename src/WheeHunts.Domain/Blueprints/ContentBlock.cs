using System.Text.Json;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// One piece of a Scene's layout: a puzzle-type instance. Text and images are display types, a code word is
/// an interactive one; the layout is simply the order of the blocks. <see cref="VisibleWhen"/> hides the
/// block until a condition holds.
/// </summary>
public sealed record ContentBlock(string Id, string Type, JsonElement Config, Condition? VisibleWhen);

public static class Identifiers
{
    public const int MaxLength = 64;

    /// <summary>Ids chosen by authors (blocks, characters). No "/" because state keys use it as a separator.</summary>
    public static bool IsValid(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= MaxLength && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}

public static class BlockParser
{
    public const int MaxBlocksPerScene = 50;

    public static IReadOnlyList<ContentBlock> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<ContentBlock> Parse(JsonElement array, string path = "$")
    {
        var items = Obj.Array(array, path);
        if (items.Count > MaxBlocksPerScene)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxBlocksPerScene} blocks per scene.");
        }

        var blocks = new List<ContentBlock>();
        for (var i = 0; i < items.Count; i++)
        {
            var block = ParseBlock(items[i], $"{path}[{i}]");
            if (blocks.Any(b => b.Id == block.Id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}[{i}].id", $"Block id '{block.Id}' is used twice.");
            }

            blocks.Add(block);
        }

        return blocks;
    }

    private static ContentBlock ParseBlock(JsonElement element, string path)
    {
        var o = Obj.Of(element, path);
        var id = o.String("id");
        if (!Identifiers.IsValid(id))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.id", "Use letters, digits, '-' and '_' (at most 64).");
        }

        var typeName = o.String("type");
        var type = PuzzleTypes.Find(typeName)
            ?? throw new RuleParseException("rules.unknown-type", $"{path}.type", $"Unknown block type '{typeName}'. Known: {string.Join(", ", PuzzleTypes.Ids)}.");

        var config = o.Required("config");
        type.ValidateConfig(config, $"{path}.config");

        var visibleWhen = o.Get("visibleWhen") is { } when ? RuleParser.ParseCondition(when, $"{path}.visibleWhen") : null;
        o.Finish();
        return new ContentBlock(id, typeName, config.Clone(), visibleWhen);
    }
}

/// <summary>A role a player can take. Names are shown to players; attributes are for rules.</summary>
public sealed record CharacterDefinition(string Id, string Name, IReadOnlyDictionary<string, JsonElement> Attributes);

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

            o.Finish();
            if (characters.Any(c => c.Id == id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{p}.id", $"Character id '{id}' is used twice.");
            }

            characters.Add(new CharacterDefinition(id, name, attributes));
        }

        return characters;
    }
}

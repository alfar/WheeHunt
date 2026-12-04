using System.Text.Json;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A kind of thing players can carry or find, defined on the Blueprint. Rules refer to it by <see cref="Id"/>;
/// players see <see cref="Name"/>, <see cref="Description"/> and the <see cref="Icon"/>, which is a
/// <see cref="MediaReference"/> document (a public image, an address, a cell of a sprite sheet or a slot the parent
/// fills with a photo of the real object), or null for none.
/// </summary>
public sealed record ItemDefinition(string Id, string Name, string? Description, JsonElement? Icon);

public static class ItemParser
{
    public const int MaxItems = 100;
    public const int MaxNameLength = 50;
    public const int MaxDescriptionLength = 300;

    /// <summary>
    /// Rules take any text as an item id and existing plans use Danish letters ("nøgle"), so definitions allow
    /// letters of any language, unlike the ASCII-only block ids. No "/" or spaces: state keys use "/" as a separator.
    /// </summary>
    public static bool IsValidId(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= Identifiers.MaxLength && id.All(c => char.IsLetterOrDigit(c) || c is '_' or '-');

    public static IReadOnlyList<ItemDefinition> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    public static IReadOnlyList<ItemDefinition> Parse(JsonElement array, string path = "$")
    {
        var entries = Obj.Array(array, path);
        if (entries.Count > MaxItems)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxItems} items.");
        }

        var items = new List<ItemDefinition>();
        for (var i = 0; i < entries.Count; i++)
        {
            var p = $"{path}[{i}]";
            var o = Obj.Of(entries[i], p);
            var id = o.String("id");
            if (!IsValidId(id))
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.id", "Use letters, digits, '-' and '_' (at most 64).");
            }

            var name = ConfigChecks.Text(o, "name", MaxNameLength).Trim();
            var description = ConfigChecks.OptionalText(o, "description", MaxDescriptionLength)?.Trim();
            JsonElement? icon = null;
            if (o.Has("icon"))
            {
                MediaReference.Validate(o, "icon");
                icon = o.Get("icon")!.Value.Clone();
            }

            o.Finish();
            if (items.Any(x => x.Id == id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{p}.id", $"Item id '{id}' is used twice.");
            }

            items.Add(new ItemDefinition(id, name, description, icon));
        }

        return items;
    }
}

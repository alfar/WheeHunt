using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// Where some of an item lies when a game starts: on the floor of a Scene (<see cref="SceneId"/>) or in the
/// inventory of a Character (<see cref="CharacterId"/>), exactly one of the two.
/// </summary>
public sealed record ItemPlacement(string? SceneId, string? CharacterId, int Count);

/// <summary>
/// A kind of thing players can carry or find, defined on the Blueprint. Rules refer to it by <see cref="Id"/>;
/// players see <see cref="Name"/>, <see cref="Description"/> and the <see cref="Icon"/>, which is a
/// <see cref="MediaReference"/> document (a public image, an address, a cell of a sprite sheet or a slot the parent
/// fills with a photo of the real object), or null for none. <see cref="Start"/> says where it lies when a game
/// starts, so a plan does not need a rule to hand out what the players begin with.
/// </summary>
public sealed record ItemDefinition(string Id, string Name, string? Description, JsonElement? Icon, IReadOnlyList<ItemPlacement> Start);

public static class ItemParser
{
    public const int MaxItems = 100;
    public const int MaxNameLength = 50;
    public const int MaxDescriptionLength = 300;
    public const int MaxPlacementsPerItem = 20;
    public const int MaxCountPerPlacement = 99;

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

            var start = o.Get("start") is { } startElement ? ParseStart(startElement, $"{p}.start") : [];
            o.Finish();
            if (items.Any(x => x.Id == id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{p}.id", $"Item id '{id}' is used twice.");
            }

            items.Add(new ItemDefinition(id, name, description, icon, start));
        }

        return items;
    }

    private static IReadOnlyList<ItemPlacement> ParseStart(JsonElement element, string path)
    {
        var entries = Obj.Array(element, path);
        if (entries.Count > MaxPlacementsPerItem)
        {
            throw new RuleParseException("rules.invalid-value", path, $"At most {MaxPlacementsPerItem} places per item.");
        }

        var placements = new List<ItemPlacement>();
        for (var i = 0; i < entries.Count; i++)
        {
            var p = $"{path}[{i}]";
            var o = Obj.Of(entries[i], p);
            var scene = o.OptionalString("scene");
            var character = o.OptionalString("character");
            if ((scene is null) == (character is null))
            {
                throw new RuleParseException("rules.invalid-value", p, "Give either a scene or a character, not both and not neither.");
            }

            if (scene is not null && !Guid.TryParseExact(scene, "D", out _))
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.scene", "Expected the id of a scene.");
            }

            if (character is not null && !Identifiers.IsValid(character))
            {
                throw new RuleParseException("rules.invalid-value", $"{p}.character", "Use letters, digits, '-' and '_' (at most 64).");
            }

            var count = ConfigChecks.OptionalInt(o, "count", 1, MaxCountPerPlacement, 1);
            o.Finish();

            var placement = new ItemPlacement(scene, character, count);
            if (placements.Any(x => x.SceneId == scene && x.CharacterId == character))
            {
                throw new RuleParseException("rules.duplicate-id", p, "This place is listed twice for the item. Use one entry with a count.");
            }

            placements.Add(placement);
        }

        return placements;
    }

    /// <summary>Writes definitions back as the JSON the parser reads.</summary>
    public static string ToJson(IEnumerable<ItemDefinition> items) =>
        new JsonArray(items.Select(item =>
        {
            var node = new JsonObject { ["id"] = item.Id, ["name"] = item.Name };
            if (item.Description is not null) node["description"] = item.Description;
            if (item.Icon is { } icon) node["icon"] = JsonNode.Parse(icon.GetRawText());
            if (item.Start.Count > 0)
            {
                node["start"] = new JsonArray(item.Start.Select(s =>
                {
                    var place = new JsonObject();
                    if (s.SceneId is not null) place["scene"] = s.SceneId; else place["character"] = s.CharacterId;
                    place["count"] = s.Count;
                    return (JsonNode)place;
                }).ToArray());
            }

            return (JsonNode)node;
        }).ToArray()).ToJsonString();
}

using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Play;

public sealed record PlayScene(string Id, IReadOnlyList<ContentBlock> Blocks);

/// <summary>
/// What a Session plays: the Blueprint as it was when the Session started. Editing the Blueprint later never
/// changes a game in progress. It holds only what play needs (author-facing titles and notes stay behind).
/// </summary>
public sealed class PlayContent
{
    /// <summary>
    /// The default role: used when a Blueprint defines no Characters (everyone on the team is the same Character), and
    /// when every Character starts in a Scene so none can be picked at the start. "team" is reserved for it.
    /// </summary>
    public const string ImplicitCharacterId = "team";

    private PlayContent(
        string title, string? startSceneId, IReadOnlyList<PlayScene> scenes, IReadOnlyList<CharacterDefinition> characters,
        IReadOnlyList<ItemDefinition> items, RuleSet rules)
    {
        Title = title;
        StartSceneId = startSceneId;
        Scenes = scenes;
        Characters = characters;
        Items = items;
        Rules = rules;
    }

    /// <summary>The items the Blueprint defines (name, description, icon). Rules may use ids that are not listed.</summary>
    public IReadOnlyList<ItemDefinition> Items { get; }

    public ItemDefinition? FindItem(string id) => Items.FirstOrDefault(i => i.Id == id);

    public string Title { get; }

    public string? StartSceneId { get; }

    public IReadOnlyList<PlayScene> Scenes { get; }

    public IReadOnlyList<CharacterDefinition> Characters { get; }

    /// <summary>
    /// The default role is the implicit "team" when there are real roles besides it. It is never offered as a choice:
    /// a phone is given it when no role can be picked at the start, and cannot go back to it.
    /// </summary>
    public bool IsDefaultRole(string characterId) => characterId == ImplicitCharacterId && Characters.Count > 1;

    /// <summary>The roles a phone with no role may pick: those that do not start in a Scene (and not the default role).</summary>
    public IReadOnlyList<CharacterDefinition> PickableAtStart =>
        Characters.Where(c => c.StartScene is null && c.Id != ImplicitCharacterId).ToList();

    public RuleSet Rules { get; }

    public PlayScene? FindScene(string sceneId) => Scenes.FirstOrDefault(s => s.Id == sceneId);

    /// <summary>The connections that point at a Scene.</summary>
    public IEnumerable<PlayConnection> ConnectionsTo(string sceneId) => Connections.Where(c => c.To == sceneId);

    /// <summary>The connections between Scenes. A game started before connections were enforced has none, so it is not gated.</summary>
    public IReadOnlyList<PlayConnection> Connections { get; private init; } = [];

    /// <summary>
    /// Freezes a Blueprint into the JSON stored with the Session. A slot (a picture the Hunt fills with its own photo) is
    /// replaced by the Hunt's photo of it; one without a photo stays a slot and shows no image.
    /// </summary>
    public static string Snapshot(Blueprint blueprint, IReadOnlyDictionary<string, Guid>? slotPhotos = null)
    {
        var photos = slotPhotos ?? new Dictionary<string, Guid>();
        var scenes = new JsonArray();
        foreach (var scene in blueprint.Scenes)
        {
            scenes.Add(new JsonObject
            {
                ["id"] = scene.Id.ToString(),
                ["blocks"] = SubstituteSlots(JsonNode.Parse(scene.BlocksJson), photos),
            });
        }

        var connections = new JsonArray(blueprint.Connections.Select(c =>
        {
            var node = new JsonObject { ["from"] = c.FromSceneId.ToString(), ["to"] = c.ToSceneId.ToString(), ["enforced"] = c.Enforced };
            if (c.UnlockWhenJson is not null) node["unlockWhen"] = JsonNode.Parse(c.UnlockWhenJson);
            return (JsonNode)node;
        }).ToArray());

        // The roles, plus the default role when players need one: no roles at all, or every role starts in a Scene.
        var characters = JsonNode.Parse(blueprint.CharactersJson)!.AsArray();
        if (CharacterParser.NeedsDefaultRole(blueprint.Characters))
        {
            characters.Add(new JsonObject
            {
                ["id"] = ImplicitCharacterId,
                ["name"] = blueprint.Language?.StartsWith("da", StringComparison.OrdinalIgnoreCase) == true ? "Holdet" : "Team",
            });
        }

        return new JsonObject
        {
            ["title"] = blueprint.Title,
            ["startSceneId"] = blueprint.StartSceneId?.ToString(),
            ["scenes"] = scenes,
            ["characters"] = characters,
            ["items"] = SubstituteSlots(JsonNode.Parse(blueprint.ItemsJson), photos),
            ["connections"] = connections,
            ["rules"] = JsonNode.Parse(blueprint.RulesJson),
        }.ToJsonString();
    }

    private static string? TextOf(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Swaps every <c>{ "kind": "slot", "slot": "x" }</c> that has a photo for <c>{ "kind": "asset", "mediaId": "..." }</c>.</summary>
    private static JsonNode? SubstituteSlots(JsonNode? node, IReadOnlyDictionary<string, Guid> photos)
    {
        switch (node)
        {
            case JsonObject obj when TextOf(obj["kind"]) == "slot" && TextOf(obj["slot"]) is { } slot && photos.TryGetValue(slot, out var photo):
                return new JsonObject { ["kind"] = "asset", ["mediaId"] = photo.ToString() };
            case JsonObject obj:
                foreach (var (key, child) in obj.ToList())
                {
                    var replaced = SubstituteSlots(child, photos);
                    if (!ReferenceEquals(replaced, child)) obj[key] = replaced;
                }

                return obj;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var child = array[i];
                    var replaced = SubstituteSlots(child, photos);
                    if (!ReferenceEquals(replaced, child)) array[i] = replaced;
                }

                return array;
            default:
                return node;
        }
    }

    public static PlayContent Parse(string snapshotJson)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var root = doc.RootElement;

        var scenes = root.GetProperty("scenes").EnumerateArray()
            .Select(s => new PlayScene(s.GetProperty("id").GetString()!, BlockParser.Parse(s.GetProperty("blocks"))))
            .ToList();

        var characters = CharacterParser.Parse(root.GetProperty("characters"));
        var rules = RuleParser.ParseRuleSet(root.GetProperty("rules")) with
        {
            CharacterAttributes = characters.ToDictionary(c => c.Id, c => c.Attributes, StringComparer.Ordinal),
        };

        return new PlayContent(
            root.GetProperty("title").GetString()!,
            root.TryGetProperty("startSceneId", out var start) ? start.GetString() : null,
            scenes,
            characters,
            // A game started before items existed has no "items" in its snapshot.
            root.TryGetProperty("items", out var items) ? ItemParser.Parse(items) : [],
            rules)
        {
            Connections = root.TryGetProperty("connections", out var connections)
                ? connections.EnumerateArray().Select(ParseConnection).ToList()
                : [],
        };
    }

    private static PlayConnection ParseConnection(JsonElement c) =>
        new(
            c.GetProperty("from").GetString()!,
            c.GetProperty("to").GetString()!,
            c.GetProperty("enforced").GetBoolean(),
            c.TryGetProperty("unlockWhen", out var when) ? RuleParser.ParseCondition(when) : null);
}

/// <summary>A link between two Scenes as the game plays it. <see cref="UnlockWhen"/> only applies when it is <see cref="Enforced"/>.</summary>
public sealed record PlayConnection(string From, string To, bool Enforced, Condition? UnlockWhen);

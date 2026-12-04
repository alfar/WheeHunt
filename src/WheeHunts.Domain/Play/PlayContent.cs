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
    /// <summary>Used when a Blueprint defines no Characters: everyone on the team is the same Character.</summary>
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

    public RuleSet Rules { get; }

    public PlayScene? FindScene(string sceneId) => Scenes.FirstOrDefault(s => s.Id == sceneId);

    /// <summary>Freezes a Blueprint into the JSON stored with the Session.</summary>
    public static string Snapshot(Blueprint blueprint)
    {
        var scenes = new JsonArray();
        foreach (var scene in blueprint.Scenes)
        {
            scenes.Add(new JsonObject
            {
                ["id"] = scene.Id.ToString(),
                ["blocks"] = JsonNode.Parse(scene.BlocksJson),
            });
        }

        var characters = blueprint.Characters.Count > 0
            ? JsonNode.Parse(blueprint.CharactersJson)
            : new JsonArray(new JsonObject
            {
                ["id"] = ImplicitCharacterId,
                ["name"] = blueprint.Language?.StartsWith("da", StringComparison.OrdinalIgnoreCase) == true ? "Holdet" : "Team",
            });

        return new JsonObject
        {
            ["title"] = blueprint.Title,
            ["startSceneId"] = blueprint.StartSceneId?.ToString(),
            ["scenes"] = scenes,
            ["characters"] = characters,
            ["items"] = JsonNode.Parse(blueprint.ItemsJson),
            ["rules"] = JsonNode.Parse(blueprint.RulesJson),
        }.ToJsonString();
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
            rules);
    }
}

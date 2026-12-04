using System.Text.Json;
using WheeHunts.Domain.Catalogue;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The shareable definition of a hunt: scenes and the connections between them. It holds no personal
/// photos or places (those belong to a Hunt, a later concept). All changes go through this aggregate
/// so its invariants hold.
/// </summary>
public sealed class Blueprint
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 4000;
    public const int MaxLanguageLength = 35; // BCP 47 tags are short; this is generous.
    public const int MaxBlocksJsonLength = 200_000;
    public const int MaxSetupBlocksJsonLength = 200_000;
    public const int MaxCharactersJsonLength = 50_000;
    public const int MaxItemsJsonLength = 100_000;
    public const int MaxRulesJsonLength = 500_000;

    private readonly List<Scene> _scenes = [];
    private readonly List<Connection> _connections = [];

    // Required by EF Core.
    private Blueprint() { }

    private Blueprint(Guid id, Guid ownerId, DateTimeOffset now)
    {
        Id = id;
        OwnerId = ownerId;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Title { get; private set; } = null!;

    public string? Description { get; private set; }

    /// <summary>Language of the free-text content (BCP 47, for example "da"). Optional.</summary>
    public string? Language { get; private set; }

    /// <summary>The Scene a new Session starts in. Optional while the Blueprint is being drafted.</summary>
    public Guid? StartSceneId { get; private set; }

    public Lineage? Lineage { get; private set; }

    /// <summary>The Characters players can take, as JSON. Stored as jsonb; use <see cref="Characters"/>.</summary>
    public string CharactersJson { get; private set; } = "[]";

    /// <summary>The items players can carry or find, as JSON (see <see cref="ItemParser"/>). Stored as jsonb.</summary>
    public string ItemsJson { get; private set; } = "[]";

    /// <summary>The Interactions and State defaults, as JSON (see RuleParser). Stored as jsonb.</summary>
    public string RulesJson { get; private set; } = "{}";

    public IReadOnlyList<ItemDefinition> Items => ItemParser.Parse(ItemsJson);

    public IReadOnlyList<CharacterDefinition> Characters => CharacterParser.Parse(CharactersJson);

    public RuleSet Rules => RuleParser.ParseRuleSet(RulesJson);

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<Scene> Scenes => _scenes;

    public IReadOnlyList<Connection> Connections => _connections;

    public static Blueprint Create(
        Guid ownerId, string title, string? description, string? language, DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new DomainException("blueprint.owner.required", "A blueprint needs an owner.");
        }

        var blueprint = new Blueprint(Guid.CreateVersion7(), ownerId, now);
        blueprint.SetDetails(title, description, language);
        return blueprint;
    }

    public void UpdateDetails(string title, string? description, string? language, DateTimeOffset now)
    {
        SetDetails(title, description, language);
        Touch(now);
    }

    public Scene AddScene(
        string title, string? description, SceneMedium medium, string? place, DateTimeOffset now)
    {
        var scene = new Scene(Guid.CreateVersion7(), title, description, medium, place);
        _scenes.Add(scene);

        // The first Scene is the natural start; the author can change it.
        StartSceneId ??= scene.Id;

        Touch(now);
        return scene;
    }

    public void UpdateScene(
        Guid sceneId, string title, string? description, SceneMedium medium, string? place, DateTimeOffset now)
    {
        GetScene(sceneId).Update(title, description, medium, place);
        Touch(now);
    }

    /// <summary>Removes a Scene together with every Connection that touches it.</summary>
    public void RemoveScene(Guid sceneId, DateTimeOffset now)
    {
        var scene = GetScene(sceneId);
        _connections.RemoveAll(c => c.FromSceneId == sceneId || c.ToSceneId == sceneId);
        _scenes.Remove(scene);

        if (StartSceneId == sceneId)
        {
            StartSceneId = _scenes.Count > 0 ? _scenes[0].Id : null;
        }

        PruneRoleStartScenes();
        PruneItemPlacements();
        Touch(now);
    }

    /// <summary>A role that started in a Scene which is now gone starts nowhere.</summary>
    private void PruneRoleStartScenes()
    {
        var characters = Characters;
        var sceneIds = _scenes.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        if (characters.Any(c => c.StartScene is { } s && !sceneIds.Contains(s)))
        {
            CharactersJson = CharacterParser.ToJson(characters.Select(c => c.StartScene is { } s && !sceneIds.Contains(s) ? c with { StartScene = null } : c));
        }
    }

    public void SetStartScene(Guid sceneId, DateTimeOffset now)
    {
        GetScene(sceneId);
        StartSceneId = sceneId;
        Touch(now);
    }

    public Connection Connect(Guid fromSceneId, Guid toSceneId, bool enforced, DateTimeOffset now, JsonElement? unlockWhen = null)
    {
        GetScene(fromSceneId);
        GetScene(toSceneId);

        if (fromSceneId == toSceneId)
        {
            throw new DomainException("connection.self", "A scene cannot connect to itself.");
        }

        if (_connections.Any(c => c.FromSceneId == fromSceneId && c.ToSceneId == toSceneId))
        {
            throw new DomainException("connection.duplicate", "These scenes are already connected in that direction.");
        }

        var connection = new Connection(Guid.CreateVersion7(), fromSceneId, toSceneId, enforced, ParseUnlockWhen(unlockWhen, enforced));
        _connections.Add(connection);
        Touch(now);
        return connection;
    }

    /// <summary>
    /// Turns enforcement on or off. Turning it off drops the unlock condition, which only guards an enforced
    /// connection; turning it on keeps the condition the connection already has.
    /// </summary>
    public void SetConnectionEnforced(Guid connectionId, bool enforced, DateTimeOffset now)
    {
        var connection = GetConnection(connectionId);
        connection.Enforced = enforced;
        if (!enforced)
        {
            connection.UnlockWhenJson = null;
        }

        Touch(now);
    }

    /// <summary>
    /// Sets whether a connection is enforced and the condition that unlocks it (null for none) in one step. A condition
    /// needs an enforced connection. An invalid condition throws a <see cref="RuleParseException"/> naming the path
    /// (<c>$.unlockWhen...</c>) and changes nothing.
    /// </summary>
    public void SetConnection(Guid connectionId, bool enforced, JsonElement? unlockWhen, DateTimeOffset now)
    {
        var connection = GetConnection(connectionId);
        var json = ParseUnlockWhen(unlockWhen, enforced);
        connection.Enforced = enforced;
        connection.UnlockWhenJson = json;
        Touch(now);
    }

    private static string? ParseUnlockWhen(JsonElement? unlockWhen, bool enforced)
    {
        if (unlockWhen is not { } element || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (!enforced)
        {
            throw new DomainException("connection.unlock.not-enforced", "Only an enforced connection can have an unlock condition.");
        }

        RuleParser.ParseCondition(element, "$.unlockWhen");
        var json = JsonSerializer.Serialize(element);
        return json.Length <= Connection.MaxUnlockWhenJsonLength
            ? json
            : throw new RuleParseException("rules.invalid-value", "$.unlockWhen", $"The condition is too large (at most {Connection.MaxUnlockWhenJsonLength} characters).");
    }

    public void Disconnect(Guid connectionId, DateTimeOffset now)
    {
        _connections.Remove(GetConnection(connectionId));
        Touch(now);
    }

    /// <summary>Replaces a Scene's layout. Invalid blocks throw a <see cref="RuleParseException"/> naming the path.</summary>
    public void SetSceneBlocks(Guid sceneId, JsonElement blocks, DateTimeOffset now)
    {
        var scene = GetScene(sceneId);
        var parsed = BlockParser.Parse(blocks);

        // Block ids double as puzzle ids in rules and in State, so they are unique across the whole Blueprint.
        // That includes the blocks inside containers.
        var used = _scenes.Where(s => s.Id != sceneId).SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet();
        foreach (var (block, path) in parsed.FlattenWithPath())
        {
            if (used.Contains(block.Id))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"Block id '{block.Id}' is already used in another scene.");
            }
        }

        scene.SetBlocks(Compact(blocks, MaxBlocksJsonLength));
        Touch(now);
    }

    /// <summary>
    /// Replaces a Scene's content for the parent (setup manual, run book, reset checklist). Setup block ids only
    /// need to be unique within the Scene: they are not puzzles and never take part in rules or State.
    /// </summary>
    public void SetSceneSetupBlocks(Guid sceneId, JsonElement blocks, DateTimeOffset now)
    {
        var scene = GetScene(sceneId);
        SetupBlockParser.Parse(blocks);
        scene.SetSetupBlocks(Compact(blocks, MaxSetupBlocksJsonLength));
        Touch(now);
    }

    /// <summary>
    /// Copies a catalogue recipe's content into a Scene's setup blocks, after the ones already there. The copy
    /// belongs to the Blueprint from then on and is edited like any other content; later changes to the recipe
    /// do not reach it.
    /// </summary>
    public void AddRecipeToScene(Guid sceneId, Recipe recipe, string? language, DateTimeOffset now)
    {
        var scene = GetScene(sceneId);
        var existing = scene.SetupBlocks;
        var added = recipe.Instantiate(language, existing.Select(b => b.Id).ToHashSet(StringComparer.Ordinal));

        if (existing.Count + added.Count > SetupBlockParser.MaxBlocksPerScene)
        {
            throw new DomainException(
                "scene.setup-blocks.too-many",
                $"A scene can hold at most {SetupBlockParser.MaxBlocksPerScene} setup blocks.",
                new Dictionary<string, object?> { ["max"] = SetupBlockParser.MaxBlocksPerScene });
        }

        var json = SetupBlockParser.ToJson(existing.Concat(added));
        if (json.Length > MaxSetupBlocksJsonLength)
        {
            throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {MaxSetupBlocksJsonLength} characters).");
        }

        scene.SetSetupBlocks(json);
        Touch(now);
    }

    /// <summary>Replaces the Characters players can take.</summary>
    public void SetCharacters(JsonElement characters, DateTimeOffset now)
    {
        var parsed = CharacterParser.Parse(characters);
        var sceneIds = _scenes.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < parsed.Count; i++)
        {
            // "team" is the default role a phone plays when no role can be picked at the start.
            if (parsed[i].Id == Play.PlayContent.ImplicitCharacterId)
            {
                throw new RuleParseException("rules.invalid-value", $"$[{i}].id", $"'{Play.PlayContent.ImplicitCharacterId}' is reserved for the default role.");
            }

            if (parsed[i].StartScene is { } start && !sceneIds.Contains(start))
            {
                throw new RuleParseException("rules.invalid-value", $"$[{i}].startScene", "That scene is not part of this blueprint.");
            }
        }

        CharactersJson = Compact(characters, MaxCharactersJsonLength);
        PruneItemPlacements();
        Touch(now);
    }

    /// <summary>
    /// Replaces the item definitions. Rules keep referring to items by id, so an item that is removed here is
    /// still a valid id in rules (it then shows with its id as its name).
    /// </summary>
    public void SetItems(JsonElement items, DateTimeOffset now)
    {
        var parsed = ItemParser.Parse(items);

        // Where an item starts must be a Scene of this Blueprint or one of its Characters.
        var (scenes, characters) = PlacementHolders();
        for (var i = 0; i < parsed.Count; i++)
        {
            for (var j = 0; j < parsed[i].Start.Count; j++)
            {
                var place = parsed[i].Start[j];
                if (place.SceneId is not null && !scenes.Contains(place.SceneId))
                {
                    throw new RuleParseException("rules.invalid-value", $"$[{i}].start[{j}].scene", "That scene is not part of this blueprint.");
                }

                if (place.CharacterId is not null && !characters.Contains(place.CharacterId))
                {
                    throw new RuleParseException("rules.invalid-value", $"$[{i}].start[{j}].character", "That character is not part of this blueprint.");
                }
            }
        }

        ItemsJson = Compact(items, MaxItemsJsonLength);
        Touch(now);
    }

    /// <summary>
    /// The slots the players can see: the pictures that a Hunt fills with its own photo, used by a Scene's blocks
    /// (including the ones inside containers) or by an item's icon. Setup blocks are for the parent and are left out.
    /// </summary>
    public IReadOnlyList<string> SlotIds()
    {
        var slots = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var document in _scenes.Select(s => s.BlocksJson).Append(ItemsJson))
        {
            using var doc = JsonDocument.Parse(document);
            slots.UnionWith(Puzzles.MediaReferences.SlotsIn(doc.RootElement));
        }

        return slots.ToList();
    }

    /// <summary>The Scenes and Characters an item may start with, including the default role when players need it.</summary>
    private (HashSet<string> Scenes, HashSet<string> Characters) PlacementHolders()
    {
        var roles = Characters;
        var characters = roles.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (CharacterParser.NeedsDefaultRole(roles))
        {
            characters.Add(Play.PlayContent.ImplicitCharacterId);
        }

        return (_scenes.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal), characters);
    }

    /// <summary>Drops the starting places of Scenes and Characters that no longer exist, so no item points at nothing.</summary>
    private void PruneItemPlacements()
    {
        var items = Items;
        if (items.All(i => i.Start.Count == 0))
        {
            return;
        }

        var (scenes, characters) = PlacementHolders();
        var pruned = items
            .Select(i => i with
            {
                Start = i.Start.Where(p => p.SceneId is null ? characters.Contains(p.CharacterId!) : scenes.Contains(p.SceneId)).ToList(),
            })
            .ToList();
        if (pruned.Zip(items).Any(pair => pair.First.Start.Count != pair.Second.Start.Count))
        {
            ItemsJson = ItemParser.ToJson(pruned);
        }
    }

    /// <summary>
    /// Replaces the rules (Interactions and State defaults). Characters are defined with
    /// <see cref="SetCharacters"/>, not inside the rules.
    /// </summary>
    public void SetRules(JsonElement rules, DateTimeOffset now)
    {
        var parsed = RuleParser.ParseRuleSet(rules);
        if (parsed.CharacterAttributes.Count > 0)
        {
            throw new RuleParseException("rules.not-allowed", "$.characters", "Characters are defined on the Blueprint, not inside the rules.");
        }

        RulesJson = Compact(rules, MaxRulesJsonLength);
        Touch(now);
    }

    private static string Compact(JsonElement element, int maxLength)
    {
        var json = JsonSerializer.Serialize(element);
        return json.Length <= maxLength
            ? json
            : throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {maxLength} characters).");
    }

    private Scene GetScene(Guid sceneId) =>
        _scenes.FirstOrDefault(s => s.Id == sceneId)
        ?? throw new DomainException("scene.not-found", "Scene not found in this blueprint.");

    private Connection GetConnection(Guid connectionId) =>
        _connections.FirstOrDefault(c => c.Id == connectionId)
        ?? throw new DomainException("connection.not-found", "Connection not found in this blueprint.");

    private void SetDetails(string title, string? description, string? language)
    {
        Title = Guard.Required(title, MaxTitleLength, "blueprint.title");
        Description = Guard.Optional(description, MaxDescriptionLength, "blueprint.description");
        Language = Guard.Optional(language, MaxLanguageLength, "blueprint.language");
    }

    private void Touch(DateTimeOffset now) => UpdatedAt = now;
}

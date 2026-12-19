using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Catalogue;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The content of a game: scenes and the connections between them, roles, items and rules. A
/// <see cref="Hunts.Hunt"/> is a Plan the author is building to play at home; a <see cref="Blueprint"/> is a Plan
/// kept to reuse parts of in other hunts. All changes go through this aggregate so its invariants hold.
/// Completeness (an empty image, a code word with no answer) is not checked here: both kinds may be saved
/// unfinished, and the <see cref="PlanValidator"/> lists what is still to do for a hunt.
/// </summary>
public abstract class Plan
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
    protected Plan() { }

    protected Plan(Guid id, Guid ownerId, DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new DomainException("blueprint.owner.required", "A plan needs an owner.");
        }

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

    /// <summary>The Scene a new Session starts in. Optional while the plan is being drafted.</summary>
    public Guid? StartSceneId { get; private set; }

    public Lineage? Lineage { get; protected set; }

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

    public DateTimeOffset UpdatedAt { get; protected set; }

    public IReadOnlyList<Scene> Scenes => _scenes;

    public IReadOnlyList<Connection> Connections => _connections;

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

        // Block ids double as puzzle ids in rules and in State, so they are unique across the whole plan.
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

        // Where an item starts must be a Scene of this plan or one of its Characters.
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
            throw new RuleParseException("rules.not-allowed", "$.characters", "Characters are defined on the plan, not inside the rules.");
        }

        RulesJson = Compact(rules, MaxRulesJsonLength);
        Touch(now);
    }

    /// <summary>
    /// Copies the scenes, connections, roles, items and rules of <paramref name="fragment"/> into this plan. It does not
    /// matter whether the fragment is a Blueprint or a hunt, and nothing links the copy back to it. Scenes arrive
    /// unconnected to the rest of the plan; the author connects them. See <see cref="AddContent"/> for how ids are kept apart.
    /// A plan that is empty when the fragment arrives remembers the fragment's Blueprint as its lineage.
    /// </summary>
    public AddedFragment AddFragment(Plan fragment, DateTimeOffset now)
    {
        var lineage = fragment is Blueprint b ? new Lineage(b.Id, b.OwnerId, b.Lineage?.License) : null;
        return AddContent(FragmentContent.Of(fragment), lineage, now);
    }

    /// <summary>
    /// Adds content, making every id unique in this plan first. Scenes always get new ids. A block, item, role, hunt-level
    /// state or rule id that this plan already uses gets a suffix (<c>key</c> becomes <c>key-2</c>) in the fragment and in every
    /// rule and condition that mentions it, so the same fragment can be added twice and the two copies play independently.
    /// The default role <c>team</c> is never renamed. All of it is checked before anything is changed: a fragment that
    /// does not fit (too many roles, items or blocks) is refused and the plan stays as it was.
    /// </summary>
    internal AddedFragment AddContent(FragmentContent fragment, Lineage? lineage, DateTimeOffset now)
    {
        if (fragment.Scenes.Count == 0)
        {
            throw new DomainException("fragment.empty", "There is nothing to add: it has no scenes.");
        }

        var sceneMap = fragment.Scenes.ToDictionary(s => s.SourceId, _ => Guid.CreateVersion7());
        var incoming = Remap(fragment, sceneMap);

        // Check everything before changing anything.
        var existingBlockIds = _scenes.SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var newScenes = new List<Scene>();
        for (var i = 0; i < fragment.Scenes.Count; i++)
        {
            var source = fragment.Scenes[i];
            var blocksJson = incoming.Blocks[i]!.ToJsonString();
            if (blocksJson.Length > MaxBlocksJsonLength)
            {
                throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {MaxBlocksJsonLength} characters).");
            }

            using var doc = JsonDocument.Parse(blocksJson);
            foreach (var (block, path) in BlockParser.Parse(doc.RootElement).FlattenWithPath())
            {
                if (!existingBlockIds.Add(block.Id))
                {
                    throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"Block id '{block.Id}' is already used in another scene.");
                }
            }

            var scene = new Scene(sceneMap[source.SourceId], source.Title, source.Description, source.Medium, source.Place);
            scene.SetBlocks(blocksJson);
            scene.SetSetupBlocks(incoming.Setup[i]!.ToJsonString());
            newScenes.Add(scene);
        }

        var newConnections = fragment.Connections
            .Select((c, i) => new Connection(
                Guid.CreateVersion7(), sceneMap[c.From], sceneMap[c.To], c.Enforced, incoming.Unlocks[i]?.ToJsonString()))
            .ToList();

        var mergedCharacters = Merge(CharactersJson, incoming.Characters, MaxCharactersJsonLength);
        CharacterParser.Parse(JsonDocument.Parse(mergedCharacters).RootElement);
        var mergedItems = Merge(ItemsJson, incoming.Items, MaxItemsJsonLength);
        ItemParser.Parse(JsonDocument.Parse(mergedItems).RootElement);
        var mergedRules = MergeRules(RulesJson, incoming.Rules);
        RuleParser.ParseRuleSet(mergedRules);

        // Nothing below can fail.
        var wasEmpty = _scenes.Count == 0;
        _scenes.AddRange(newScenes);
        _connections.AddRange(newConnections);
        CharactersJson = mergedCharacters;
        ItemsJson = mergedItems;
        RulesJson = mergedRules;
        StartSceneId ??= newScenes[0].Id;
        if (wasEmpty && Lineage is null)
        {
            Lineage = lineage;
        }

        PruneRoleStartScenes();
        PruneItemPlacements();
        Touch(now);
        return new AddedFragment(
            sceneMap,
            fragment.EntryScene is { } entry ? sceneMap.GetValueOrDefault(entry) : null,
            fragment.ExitScene is { } exit ? sceneMap.GetValueOrDefault(exit) : null);
    }

    /// <summary>
    /// Appends one scene of <paramref name="source"/> to the scene <paramref name="sceneId"/> of this plan: its blocks and
    /// its setup blocks go at the end of the respective lists, and the items, roles, state and rules that belong to it are
    /// added to the plan with every id made unique (see <see cref="AddContent"/>). The scene's own title, description, place
    /// and medium stay as they are, and nothing is connected. Rules and conditions that point at other scenes of the source
    /// are left out and reported, as when lifting. Everything is checked before anything is changed.
    /// </summary>
    public MergedScene MergeIntoScene(Guid sceneId, Plan source, Guid sourceSceneId, DateTimeOffset now)
    {
        var target = GetScene(sceneId);
        var selection = PlanFragments.Select(source, [sourceSceneId]);
        var fragment = selection.Content;
        var incoming = Remap(fragment, new Dictionary<Guid, Guid> { [sourceSceneId] = sceneId });

        // Blocks: appended after the scene's own. Remap made their ids unique in the whole plan.
        var blocks = (JsonNode.Parse(target.BlocksJson) as JsonArray) ?? [];
        foreach (var node in (incoming.Blocks[0] as JsonArray ?? []).ToList())
        {
            blocks.Add(node!.DeepClone());
        }

        var blocksJson = blocks.ToJsonString();
        if (blocksJson.Length > MaxBlocksJsonLength)
        {
            throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {MaxBlocksJsonLength} characters).");
        }

        using (var doc = JsonDocument.Parse(blocksJson))
        {
            var others = _scenes.Where(s => s.Id != sceneId).SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (block, path) in BlockParser.Parse(doc.RootElement).FlattenWithPath())
            {
                if (others.Contains(block.Id))
                {
                    throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"Block id '{block.Id}' is already used in another scene.");
                }
            }
        }

        // Setup blocks are not puzzles: their ids only have to be unique within the scene.
        var setup = (JsonNode.Parse(target.SetupBlocksJson) as JsonArray) ?? [];
        var setupIncoming = (incoming.Setup[0] as JsonArray) ?? [];
        // The ids inside a columns block count too: every setup block id is unique within the scene.
        static IEnumerable<JsonObject> SetupFlat(JsonArray list) =>
            list.OfType<JsonObject>().SelectMany(b => new[] { b }.Concat(
                b["children"] is JsonObject areas ? areas.SelectMany(a => a.Value is JsonArray nested ? SetupFlat(nested) : []) : []));
        var setupTaken = SetupFlat(setup).Select(o => FragmentRefs.Text(o["id"]) ?? "").ToHashSet(StringComparer.Ordinal);
        var setupIds = UniqueIds(SetupFlat(setupIncoming).Select(o => FragmentRefs.Text(o["id"]) ?? ""), setupTaken, []);
        var setupCopy = (JsonArray)setupIncoming.DeepClone();
        foreach (var node in SetupFlat(setupCopy))
        {
            node["id"] = setupIds[FragmentRefs.Text(node["id"]) ?? ""];
        }

        foreach (var node in setupCopy.ToList())
        {
            setupCopy.Remove(node);
            setup.Add(node);
        }

        var setupJson = setup.ToJsonString();
        if (setupJson.Length > MaxSetupBlocksJsonLength)
        {
            throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {MaxSetupBlocksJsonLength} characters).");
        }

        SetupBlockParser.Parse(setupJson);

        var mergedCharacters = Merge(CharactersJson, incoming.Characters, MaxCharactersJsonLength);
        CharacterParser.Parse(JsonDocument.Parse(mergedCharacters).RootElement);
        var mergedItems = Merge(ItemsJson, incoming.Items, MaxItemsJsonLength);
        ItemParser.Parse(JsonDocument.Parse(mergedItems).RootElement);
        var mergedRules = MergeRules(RulesJson, incoming.Rules);
        RuleParser.ParseRuleSet(mergedRules);

        // Nothing below can fail.
        target.SetBlocks(blocksJson);
        target.SetSetupBlocks(setupJson);
        CharactersJson = mergedCharacters;
        ItemsJson = mergedItems;
        RulesJson = mergedRules;
        PruneRoleStartScenes();
        PruneItemPlacements();
        Touch(now);
        return new MergedScene(selection.LeftOut);
    }

    /// <summary>
    /// The fragment's parts as editable JSON with every id made unique in this plan and rewritten wherever it is mentioned.
    /// <paramref name="sceneMap"/> says where each scene of the fragment goes (source id to the scene id in this plan).
    /// </summary>
    private FragmentNodes Remap(FragmentContent fragment, IReadOnlyDictionary<Guid, Guid> sceneMap)
    {
        var incoming = FragmentNodes.Parse(fragment);
        var taken = FragmentNodes.Of(this).Ids();
        var ids = incoming.Ids();

        var puzzles = UniqueIds(ids[RefKind.Puzzle], taken[RefKind.Puzzle], []);
        var items = UniqueIds(ids[RefKind.Item], taken[RefKind.Item], []);
        var characters = UniqueIds(ids[RefKind.Character], taken[RefKind.Character], [Play.PlayContent.ImplicitCharacterId]);
        var stateNames = UniqueIds(ids[RefKind.StateName], taken[RefKind.StateName], []);
        var interactions = UniqueIds(ids[RefKind.Interaction], taken[RefKind.Interaction], []);

        string Map(RefKind kind, string id) => kind switch
        {
            RefKind.Scene => Guid.TryParseExact(id, "D", out var scene) && sceneMap.TryGetValue(scene, out var moved) ? moved.ToString() : id,
            RefKind.PiecesScene => Guid.TryParseExact(id, "D", out var cut) && sceneMap.TryGetValue(cut, out var cutMoved) ? cutMoved.ToString() : string.Empty,
            RefKind.Puzzle => puzzles[id],
            RefKind.Item => items[id],
            RefKind.Character => characters[id],
            RefKind.StateName => stateNames[id],
            RefKind.Interaction => interactions[id],
            _ => id,
        };

        incoming.Walk(Map);
        return incoming;
    }

    /// <summary>
    /// For every id in <paramref name="incoming"/>: itself, or the id with a suffix (<c>-2</c>, <c>-3</c>...) when
    /// <paramref name="taken"/> already has it. A suffixed id is not any other id of the fragment, and fits the length limit.
    /// </summary>
    private static Dictionary<string, string> UniqueIds(IEnumerable<string> incoming, ISet<string> taken, IReadOnlyCollection<string> reserved)
    {
        var ids = incoming.ToList();
        var all = new HashSet<string>(ids, StringComparer.Ordinal);
        all.UnionWith(taken);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (reserved.Contains(id) || !taken.Contains(id))
            {
                map[id] = id;
                continue;
            }

            string candidate;
            var n = 2;
            do
            {
                var suffix = $"-{n++}";
                var stem = id.Length + suffix.Length > Identifiers.MaxLength ? id[..(Identifiers.MaxLength - suffix.Length)] : id;
                candidate = stem + suffix;
            }
            while (all.Contains(candidate));

            all.Add(candidate);
            map[id] = candidate;
        }

        return map;
    }

    private static string Merge(string existingJson, JsonNode? added, int maxLength)
    {
        var merged = (JsonArray)JsonNode.Parse(existingJson)!;
        foreach (var node in (added as JsonArray ?? new JsonArray()).ToList())
        {
            merged.Add(node!.DeepClone());
        }

        var json = merged.ToJsonString();
        return json.Length <= maxLength
            ? json
            : throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {maxLength} characters).");
    }

    private static string MergeRules(string existingJson, JsonNode? added)
    {
        var merged = (JsonObject)JsonNode.Parse(existingJson)!;
        foreach (var part in new[] { "stateDefaults", "interactions" })
        {
            if (added?[part] is JsonArray more && more.Count > 0)
            {
                var list = merged[part] as JsonArray ?? new JsonArray();
                foreach (var node in more.ToList())
                {
                    list.Add(node!.DeepClone());
                }

                merged[part] = list;
            }
        }

        var json = merged.ToJsonString();
        return json.Length <= MaxRulesJsonLength
            ? json
            : throw new RuleParseException("rules.invalid-value", "$", $"The document is too large (at most {MaxRulesJsonLength} characters).");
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

    protected void SetDetails(string title, string? description, string? language)
    {
        Title = Guard.Required(title, MaxTitleLength, "blueprint.title");
        Description = Guard.Optional(description, MaxDescriptionLength, "blueprint.description");
        Language = Guard.Optional(language, MaxLanguageLength, "blueprint.language");
    }

    protected void Touch(DateTimeOffset now) => UpdatedAt = now;
}

using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Puzzles;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// Something the lift left behind, so the author can see what the Blueprint does not contain. <see cref="Kind"/> is
/// <c>rule</c> (an interaction) or <c>condition</c> (a <c>visibleWhen</c> or an unlock condition that was kept but points
/// at something outside the selection). <see cref="Id"/> is the interaction id, the block id, or the connection id.
/// <see cref="Reason"/> is <c>outside</c> (it names a scene or block that was not lifted) or <c>unattached</c> (it names
/// none of the lifted scenes or blocks, so it belongs to the whole hunt).
/// </summary>
public sealed record LeftOut(string Kind, string Id, string Reason);

public sealed record LiftResult(Blueprint Blueprint, IReadOnlyList<LeftOut> LeftOut);

/// <summary>
/// What adding a fragment to a plan did: where each scene of the fragment went (source scene id to the new id), and
/// where the fragment's marked entry and exit scenes ended up, so the editor can say "connect these".
/// </summary>
public sealed record AddedFragment(IReadOnlyDictionary<Guid, Guid> Scenes, Guid? EntrySceneId, Guid? ExitSceneId);

/// <summary>What merging a scene into another did not take along (see <see cref="Plan.MergeIntoScene"/>).</summary>
public sealed record MergedScene(IReadOnlyList<LeftOut> LeftOut);

internal sealed record FragmentScene(
    Guid SourceId, string Title, string? Description, SceneMedium Medium, string? Place, string BlocksJson, string SetupBlocksJson);

internal sealed record FragmentConnection(Guid From, Guid To, bool Enforced, string? UnlockWhenJson);

/// <summary>
/// A plan's content cut loose from the plan: what is copied into another plan. Every id in it is still the id it had
/// in its source; <see cref="Plan.AddContent"/> makes them unique in the plan it is copied into.
/// </summary>
internal sealed record FragmentContent(
    IReadOnlyList<FragmentScene> Scenes,
    IReadOnlyList<FragmentConnection> Connections,
    string CharactersJson,
    string ItemsJson,
    string RulesJson,
    Guid? EntryScene,
    Guid? ExitScene)
{
    /// <summary>All of a plan's content. It does not matter whether the plan is a hunt or a blueprint.</summary>
    public static FragmentContent Of(Plan plan) => new(
        plan.Scenes.Select(s => new FragmentScene(s.Id, s.Title, s.Description, s.Medium, s.Place, s.BlocksJson, s.SetupBlocksJson)).ToList(),
        plan.Connections.Select(c => new FragmentConnection(c.FromSceneId, c.ToSceneId, c.Enforced, c.UnlockWhenJson)).ToList(),
        plan.CharactersJson,
        plan.ItemsJson,
        plan.RulesJson,
        (plan as Blueprint)?.EntrySceneId,
        (plan as Blueprint)?.ExitSceneId);

    /// <summary>The uploaded images the content refers to.</summary>
    public IReadOnlySet<Guid> MediaIds()
    {
        var ids = new HashSet<Guid>();
        foreach (var json in Scenes.SelectMany(s => new[] { s.BlocksJson, s.SetupBlocksJson }).Append(ItemsJson))
        {
            using var doc = JsonDocument.Parse(json);
            ids.UnionWith(MediaReferences.In(doc.RootElement));
        }

        return ids;
    }

    /// <summary>
    /// The same content with every image that is not in <paramref name="publicMedia"/> cleared to an empty image. A
    /// Blueprint is shareable, so no private photo may travel with it.
    /// </summary>
    public FragmentContent WithoutPrivateMedia(IReadOnlySet<Guid> publicMedia)
    {
        string Clean(string json) => CleanMedia(JsonNode.Parse(json), publicMedia)!.ToJsonString();
        return this with
        {
            Scenes = Scenes.Select(s => s with { BlocksJson = Clean(s.BlocksJson), SetupBlocksJson = Clean(s.SetupBlocksJson) }).ToList(),
            ItemsJson = Clean(ItemsJson),
        };
    }

    private static JsonNode? CleanMedia(JsonNode? node, IReadOnlySet<Guid> publicMedia)
    {
        switch (node)
        {
            case JsonObject o when IsPrivateReference(o, publicMedia):
                return new JsonObject { ["kind"] = "none" };
            case JsonObject o:
                foreach (var (key, child) in o.ToList())
                {
                    var cleaned = CleanMedia(child, publicMedia);
                    if (!ReferenceEquals(cleaned, child))
                    {
                        o[key] = cleaned;
                    }
                }

                return o;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++)
                {
                    var child = a[i];
                    var cleaned = CleanMedia(child, publicMedia);
                    if (!ReferenceEquals(cleaned, child))
                    {
                        a[i] = cleaned;
                    }
                }

                return a;
            default:
                return node;
        }
    }

    /// <summary>An uploaded image that is not public, or a sprite whose sheet is one.</summary>
    private static bool IsPrivateReference(JsonObject o, IReadOnlySet<Guid> publicMedia)
    {
        bool PrivateAsset(JsonObject reference) =>
            FragmentRefs.Text(reference["kind"]) == "asset"
            && Guid.TryParseExact(FragmentRefs.Text(reference["mediaId"]), "D", out var id)
            && !publicMedia.Contains(id);

        return FragmentRefs.Text(o["kind"]) switch
        {
            "asset" => PrivateAsset(o),
            "sprite" => o["sheet"] is JsonObject sheet && PrivateAsset(sheet),
            _ => false,
        };
    }
}

/// <summary>
/// The parts of a fragment as editable JSON, so ids can be rewritten in place. Parse it from the content that is
/// about to be copied, or look at the plan it is copied into to see which ids are taken.
/// </summary>
internal sealed class FragmentNodes
{
    public List<JsonNode?> Blocks { get; init; } = [];

    /// <summary>The setup blocks of each scene, in the same order as <see cref="Blocks"/>.</summary>
    public List<JsonNode?> Setup { get; init; } = [];

    public List<JsonNode?> Unlocks { get; init; } = [];

    public JsonNode? Characters { get; init; }

    public JsonNode? Items { get; init; }

    public JsonNode? Rules { get; init; }

    public static FragmentNodes Parse(FragmentContent content) => new()
    {
        Blocks = content.Scenes.Select(s => JsonNode.Parse(s.BlocksJson)).ToList(),
        Setup = content.Scenes.Select(s => JsonNode.Parse(s.SetupBlocksJson)).ToList(),
        Unlocks = content.Connections.Select(c => c.UnlockWhenJson is null ? null : JsonNode.Parse(c.UnlockWhenJson)).ToList(),
        Characters = JsonNode.Parse(content.CharactersJson),
        Items = JsonNode.Parse(content.ItemsJson),
        Rules = JsonNode.Parse(content.RulesJson),
    };

    public static FragmentNodes Of(Plan plan) => Parse(FragmentContent.Of(plan));

    public void Walk(RefMap map)
    {
        foreach (var blocks in Blocks)
        {
            FragmentRefs.Blocks(blocks, map);
        }

        foreach (var setup in Setup)
        {
            FragmentRefs.SetupBlocks(setup, map);
        }

        foreach (var unlock in Unlocks)
        {
            FragmentRefs.Condition(unlock, map);
        }

        FragmentRefs.Characters(Characters, map);
        FragmentRefs.Items(Items, map);
        FragmentRefs.RuleSet(Rules, map);
    }

    /// <summary>The ids found by kind.</summary>
    public Dictionary<RefKind, HashSet<string>> Ids()
    {
        var found = Enum.GetValues<RefKind>().ToDictionary(k => k, _ => new HashSet<string>(StringComparer.Ordinal));
        Walk((kind, id) =>
        {
            found[kind].Add(id);
            return id;
        });
        return found;
    }
}

/// <summary>A choice of scenes in a plan, ready to become a Blueprint once the host has said which of its images are public.</summary>
public sealed class LiftSelection
{
    private readonly FragmentContent _content;
    private readonly Guid _ownerId;
    private readonly string? _language;

    internal LiftSelection(FragmentContent content, Guid ownerId, string? language, IReadOnlyList<LeftOut> leftOut)
    {
        _content = content;
        _ownerId = ownerId;
        _language = language;
        LeftOut = leftOut;
    }

    internal FragmentContent Content => _content;

    /// <summary>What the lift left behind (see <see cref="Blueprints.LeftOut"/>).</summary>
    public IReadOnlyList<LeftOut> LeftOut { get; }

    /// <summary>The uploaded images the selection uses. The host says which of them are public before <see cref="ToBlueprint"/>.</summary>
    public IReadOnlySet<Guid> MediaIds => _content.MediaIds();

    /// <summary>
    /// The Blueprint. Every image that is not in <paramref name="publicMedia"/> is cleared, and scene places (the name
    /// of a room in someone's home) are left out, so nothing personal travels with it.
    /// </summary>
    public LiftResult ToBlueprint(string title, string? description, IReadOnlySet<Guid> publicMedia, DateTimeOffset now)
    {
        var blueprint = Blueprint.Create(_ownerId, title, description, _language, now);
        blueprint.AddContent(_content.WithoutPrivateMedia(publicMedia), lineage: null, now);
        return new LiftResult(blueprint, LeftOut);
    }
}

public static class PlanFragments
{
    /// <summary>
    /// Chooses what lifting <paramref name="sceneIds"/> out of <paramref name="source"/> would take: the scenes and the
    /// connections between them, the interactions that are about these scenes and nothing else, the items that start in
    /// them or that those interactions use, the roles that start in them or that those interactions use, and the state
    /// defaults that belong to all of that. The source is not changed.
    /// </summary>
    public static LiftSelection Select(Plan source, IReadOnlyCollection<Guid> sceneIds)
    {
        if (sceneIds.Count == 0)
        {
            throw new DomainException("lift.empty", "Pick at least one scene to lift.");
        }

        var wanted = sceneIds.ToHashSet();
        if (wanted.FirstOrDefault(id => source.Scenes.All(s => s.Id != id)) is var missing && missing != Guid.Empty)
        {
            throw new DomainException("scene.not-found", "Scene not found in this blueprint.");
        }

        var selected = source.Scenes.Where(s => wanted.Contains(s.Id)).ToList();
        var sceneTexts = selected.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        var blockNodes = selected.ToDictionary(s => s.Id, s => JsonNode.Parse(s.BlocksJson));
        var puzzleIds = selected.SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var leftOut = new List<LeftOut>();

        bool IsInside((RefKind Kind, string Id) r) => r.Kind == RefKind.Scene ? sceneTexts.Contains(r.Id) : puzzleIds.Contains(r.Id);
        bool IsPlace((RefKind Kind, string Id) r) => r.Kind is RefKind.Scene or RefKind.Puzzle;

        // An interaction is lifted when it is about the selection and about nothing outside it.
        var rules = JsonNode.Parse(source.RulesJson) as JsonObject;
        var keptInteractions = new JsonArray();
        var used = new Dictionary<RefKind, HashSet<string>>();
        foreach (var kind in Enum.GetValues<RefKind>())
        {
            used[kind] = new HashSet<string>(StringComparer.Ordinal);
        }

        void Use(IEnumerable<(RefKind Kind, string Id)> refs)
        {
            foreach (var (kind, id) in refs)
            {
                used[kind].Add(id);
            }
        }

        if (rules?["interactions"] is JsonArray interactions)
        {
            foreach (var interaction in interactions)
            {
                var refs = FragmentRefs.Collect(m => FragmentRefs.Interaction(interaction, m));
                var places = refs.Where(IsPlace).ToList();
                var outside = places.Any(r => !IsInside(r));
                if (places.Any(IsInside) && !outside)
                {
                    keptInteractions.Add(interaction!.DeepClone());
                    Use(refs);
                }
                else
                {
                    leftOut.Add(new LeftOut("rule", FragmentRefs.Text(interaction?["id"]) ?? "", outside ? "outside" : "unattached"));
                }
            }
        }

        // A block that is shown only when something outside the selection holds is kept, because dropping the condition
        // would show it early; it is reported instead.
        foreach (var scene in selected)
        {
            foreach (var (blockId, condition) in FragmentRefs.VisibleWhens(blockNodes[scene.Id]))
            {
                var refs = FragmentRefs.Collect(m => FragmentRefs.Condition(condition, m));
                Use(refs);
                if (refs.Where(IsPlace).Any(r => !IsInside(r)))
                {
                    leftOut.Add(new LeftOut("condition", blockId, "outside"));
                }
            }
        }

        var connections = source.Connections.Where(c => wanted.Contains(c.FromSceneId) && wanted.Contains(c.ToSceneId)).ToList();
        foreach (var connection in connections.Where(c => c.UnlockWhenJson is not null))
        {
            var condition = JsonNode.Parse(connection.UnlockWhenJson!);
            var refs = FragmentRefs.Collect(m => FragmentRefs.Condition(condition, m));
            Use(refs);
            if (refs.Where(IsPlace).Any(r => !IsInside(r)))
            {
                leftOut.Add(new LeftOut("condition", connection.Id.ToString(), "outside"));
            }
        }

        // Items start in a selected scene, or are used by what was lifted.
        var itemNodes = (JsonNode.Parse(source.ItemsJson) as JsonArray ?? []).OfType<JsonObject>().ToList();
        var keptItems = itemNodes
            .Where(i => used[RefKind.Item].Contains(FragmentRefs.Text(i["id"]) ?? "")
                || (i["start"] as JsonArray ?? []).OfType<JsonObject>().Any(p => FragmentRefs.Text(p["scene"]) is { } s && sceneTexts.Contains(s)))
            .ToList();

        // Roles start in a selected scene, or are used by what was lifted.
        var roleNodes = (JsonNode.Parse(source.CharactersJson) as JsonArray ?? []).OfType<JsonObject>().ToList();
        var keptRoles = roleNodes
            .Where(r => used[RefKind.Character].Contains(FragmentRefs.Text(r["id"]) ?? "")
                || (FragmentRefs.Text(r["startScene"]) is { } s && sceneTexts.Contains(s)))
            .ToList();
        var keptRoleIds = keptRoles.Select(r => FragmentRefs.Text(r["id"])!).ToHashSet(StringComparer.Ordinal);
        var keptItemIds = keptItems.Select(i => FragmentRefs.Text(i["id"])!).ToHashSet(StringComparer.Ordinal);

        var itemsOut = new JsonArray();
        foreach (var item in keptItems)
        {
            var copy = (JsonObject)item.DeepClone();
            if (copy["start"] is JsonArray places)
            {
                // A starting place outside the selection is dropped; "team" is the default role and goes wherever it is valid.
                var inside = places.OfType<JsonObject>()
                    .Where(p => FragmentRefs.Text(p["scene"]) is { } s
                        ? sceneTexts.Contains(s)
                        : FragmentRefs.Text(p["character"]) is { } c && (keptRoleIds.Contains(c) || c == Play.PlayContent.ImplicitCharacterId))
                    .Select(p => p.DeepClone())
                    .ToArray();
                if (inside.Length == 0)
                {
                    copy.Remove("start");
                }
                else
                {
                    copy["start"] = new JsonArray(inside);
                }
            }

            itemsOut.Add(copy);
        }

        var rolesOut = new JsonArray();
        foreach (var role in keptRoles)
        {
            var copy = (JsonObject)role.DeepClone();
            if (FragmentRefs.Text(copy["startScene"]) is { } start && !sceneTexts.Contains(start))
            {
                copy.Remove("startScene");
            }

            rolesOut.Add(copy);
        }

        // A default is lifted when what it belongs to was.
        var defaultsOut = new JsonArray();
        if (rules?["stateDefaults"] is JsonArray defaults)
        {
            foreach (var d in defaults.OfType<JsonObject>())
            {
                var refs = FragmentRefs.Collect(m => FragmentRefs.StateRef(d["ref"], m));
                var owner = refs.Where(r => r.Kind is RefKind.Scene or RefKind.Puzzle or RefKind.Item or RefKind.Character).ToList();
                var keep = refs.Any(r => r.Kind == RefKind.StateName)
                    ? refs.Any(r => r.Kind == RefKind.StateName && used[RefKind.StateName].Contains(r.Id))
                    : owner.Count > 0
                        ? owner.All(r => r.Kind switch
                        {
                            RefKind.Scene or RefKind.Puzzle => IsInside(r),
                            RefKind.Item => keptItemIds.Contains(r.Id),
                            _ => keptRoleIds.Contains(r.Id),
                        })
                        : refs.Any(r => r.Kind == RefKind.ScopedState && used[RefKind.ScopedState].Contains(r.Id)); // "every instance"
                if (keep)
                {
                    defaultsOut.Add(d.DeepClone());
                }
            }
        }

        var rulesOut = new JsonObject();
        if (defaultsOut.Count > 0)
        {
            rulesOut["stateDefaults"] = defaultsOut;
        }

        if (keptInteractions.Count > 0)
        {
            rulesOut["interactions"] = keptInteractions;
        }

        var content = new FragmentContent(
            selected.Select(s => new FragmentScene(s.Id, s.Title, s.Description, s.Medium, null, s.BlocksJson, s.SetupBlocksJson)).ToList(),
            connections.Select(c => new FragmentConnection(c.FromSceneId, c.ToSceneId, c.Enforced, c.UnlockWhenJson)).ToList(),
            rolesOut.ToJsonString(),
            itemsOut.ToJsonString(),
            rulesOut.ToJsonString(),
            EntryScene: null,
            ExitScene: null);
        return new LiftSelection(content, source.OwnerId, source.Language, leftOut);
    }
}

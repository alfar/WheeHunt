using System.Text.Json;
using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Rules;

/// <summary>
/// The mutable world of one Session: State values, who holds which Items, where each Character is, and
/// which Secrets have been presented. The engine never changes the state it is given; it returns a copy.
/// Values are plain JSON so the whole thing is stored as jsonb and mirrored by the TypeScript fake engine.
/// </summary>
public sealed class SessionState
{
    /// <summary>State values by key, for example "hunt/wires_done" or "scene/node-3/last_seen".</summary>
    public Dictionary<string, JsonElement> Values { get; } = new(StringComparer.Ordinal);

    /// <summary>Item counts by holder key ("character/c1", "scene/hall") and item id.</summary>
    public Dictionary<string, Dictionary<string, int>> Holdings { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> CharacterScenes { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> PreviousScenes { get; } = new(StringComparer.Ordinal);

    public HashSet<string> PresentedSecrets { get; } = new(StringComparer.Ordinal);

    public SessionState Clone()
    {
        var copy = new SessionState();
        foreach (var (k, v) in Values) copy.Values[k] = v; // JsonElement is immutable
        foreach (var (holder, items) in Holdings) copy.Holdings[holder] = new(items, StringComparer.Ordinal);
        foreach (var (k, v) in CharacterScenes) copy.CharacterScenes[k] = v;
        foreach (var (k, v) in PreviousScenes) copy.PreviousScenes[k] = v;
        copy.PresentedSecrets.UnionWith(PresentedSecrets);
        return copy;
    }

    public int CountOf(string holderKey, string item) =>
        Holdings.TryGetValue(holderKey, out var items) && items.TryGetValue(item, out var n) ? n : 0;

    public void Add(string holderKey, string item, int count)
    {
        if (!Holdings.TryGetValue(holderKey, out var items))
        {
            Holdings[holderKey] = items = new(StringComparer.Ordinal);
        }

        items[item] = items.GetValueOrDefault(item) + count;
    }

    /// <summary>Removes up to <paramref name="count"/> and returns how many were actually there.</summary>
    public int Remove(string holderKey, string item, int count)
    {
        var removed = Math.Min(count, CountOf(holderKey, item));
        if (removed == 0) return 0;

        var items = Holdings[holderKey];
        if (items[item] == removed) items.Remove(item); else items[item] -= removed;
        if (items.Count == 0) Holdings.Remove(holderKey);
        return removed;
    }

    /// <summary>
    /// Called by the Session layer when players present a Secret (a scanned QR, a typed code word that
    /// matched). The rules read it through the secretPresented condition.
    /// </summary>
    public void RecordSecret(string secretId) => PresentedSecrets.Add(secretId);

    /// <summary>Moves a Character; the previous Scene only changes when the Scene actually changes.</summary>
    public void PlaceCharacter(string characterId, string sceneId)
    {
        if (CharacterScenes.TryGetValue(characterId, out var current) && current != sceneId)
        {
            PreviousScenes[characterId] = current;
        }

        CharacterScenes[characterId] = sceneId;
    }
}

/// <summary>Reads and writes <see cref="SessionState"/> as JSON (the jsonb shape, and the test vector shape).</summary>
public static class SessionStateJson
{
    public static SessionState Parse(JsonElement element, string path = "$")
    {
        var state = new SessionState();
        var o = Obj.Of(element, path);

        if (o.Get("values") is { } values)
        {
            foreach (var p in Obj.Of(values, $"{path}.values").Properties()) state.Values[p.Name] = p.Value.Clone();
        }

        if (o.Get("holdings") is { } holdings)
        {
            foreach (var holder in Obj.Of(holdings, $"{path}.holdings").Properties())
            {
                foreach (var item in Obj.Of(holder.Value, $"{path}.holdings.{holder.Name}").Properties())
                {
                    if (item.Value.ValueKind != JsonValueKind.Number || !item.Value.TryGetInt32(out var n) || n < 0)
                    {
                        throw new RuleParseException("rules.invalid-value", $"{path}.holdings.{holder.Name}.{item.Name}", "Expected a non-negative integer.");
                    }

                    if (n > 0) state.Add(holder.Name, item.Name, n);
                }
            }
        }

        ReadStrings(o, "characterScenes", state.CharacterScenes, path);
        ReadStrings(o, "previousScenes", state.PreviousScenes, path);

        if (o.Get("presentedSecrets") is { } secrets)
        {
            foreach (var s in Obj.Array(secrets, $"{path}.presentedSecrets"))
            {
                state.PresentedSecrets.Add(s.ValueKind == JsonValueKind.String ? s.GetString()! : throw new RuleParseException("rules.invalid-value", $"{path}.presentedSecrets", "Expected strings."));
            }
        }

        o.Finish();
        return state;
    }

    private static void ReadStrings(Obj o, string name, Dictionary<string, string> target, string path)
    {
        if (o.Get(name) is not { } element) return;
        foreach (var p in Obj.Of(element, $"{path}.{name}").Properties())
        {
            target[p.Name] = p.Value.ValueKind == JsonValueKind.String
                ? p.Value.GetString()!
                : throw new RuleParseException("rules.invalid-value", $"{path}.{name}.{p.Name}", "Expected a string.");
        }
    }

    /// <summary>Keys are sorted so the output is deterministic.</summary>
    public static JsonObject ToJson(SessionState state)
    {
        var values = new JsonObject();
        foreach (var (k, v) in state.Values.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            values[k] = JsonNode.Parse(v.GetRawText());
        }

        var holdings = new JsonObject();
        foreach (var (holder, items) in state.Holdings.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var o = new JsonObject();
            foreach (var (item, n) in items.OrderBy(p => p.Key, StringComparer.Ordinal)) o[item] = n;
            holdings[holder] = o;
        }

        return new JsonObject
        {
            ["values"] = values,
            ["holdings"] = holdings,
            ["characterScenes"] = Strings(state.CharacterScenes),
            ["previousScenes"] = Strings(state.PreviousScenes),
            ["presentedSecrets"] = new JsonArray(state.PresentedSecrets.Order(StringComparer.Ordinal).Select(s => (JsonNode?)JsonValue.Create(s)).ToArray()),
        };
    }

    private static JsonObject Strings(Dictionary<string, string> map)
    {
        var o = new JsonObject();
        foreach (var (k, v) in map.OrderBy(p => p.Key, StringComparer.Ordinal)) o[k] = v;
        return o;
    }
}

using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Blueprints;

/// <summary>What an id in a plan points at. Lifting and adding fragments rewrite or inspect ids by kind.</summary>
internal enum RefKind
{
    /// <summary>A scene id (a GUID in text).</summary>
    Scene,

    /// <summary>A block id, which rules also call a puzzle id.</summary>
    Puzzle,

    Item,

    Character,

    /// <summary>The name of a hunt-level state. Hunt state is global, so two copies of a fragment must not share it.</summary>
    StateName,

    /// <summary>The name of a state that belongs to a scene, item, character or puzzle. It is separate per owner, so it never clashes.</summary>
    ScopedState,

    /// <summary>The id of an interaction (rule).</summary>
    Interaction,

    /// <summary>
    /// The scene whose QR code a <c>qr-pieces</c> setup block cuts up. Like <see cref="Scene"/>, but a scene that did not come
    /// along becomes empty (an unfinished field) instead of keeping an id that means nothing in the new plan.
    /// </summary>
    PiecesScene,
}

/// <summary>Gives the id to write in place of <paramref name="id"/> (the same id to leave it alone).</summary>
internal delegate string RefMap(RefKind kind, string id);

/// <summary>
/// Walks the JSON of a plan the way the parsers read it and calls a <see cref="RefMap"/> for every id that points at a
/// scene, block, item, role, state or rule, writing back what the map returns. With a map that returns its input it only
/// looks, which is how references are collected. Knowing the shapes (instead of replacing every matching string) is what
/// keeps a text such as a hint that happens to say "key" from being rewritten.
/// </summary>
internal static class FragmentRefs
{
    public static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static void Set(JsonObject o, string property, RefKind kind, RefMap map)
    {
        if (Text(o[property]) is { } id)
        {
            o[property] = map(kind, id);
        }
    }

    // ---- Rules ----

    public static void RuleSet(JsonNode? rules, RefMap map)
    {
        if (rules is not JsonObject o)
        {
            return;
        }

        if (o["stateDefaults"] is JsonArray defaults)
        {
            foreach (var d in defaults.OfType<JsonObject>())
            {
                StateRef(d["ref"], map);
            }
        }

        if (o["interactions"] is JsonArray interactions)
        {
            foreach (var interaction in interactions)
            {
                Interaction(interaction, map);
            }
        }
    }

    public static void Interaction(JsonNode? node, RefMap map)
    {
        if (node is not JsonObject o)
        {
            return;
        }

        Set(o, "id", RefKind.Interaction, map);
        Trigger(o["on"], map);
        Condition(o["when"], map);
        Effects(o["effects"], map);
        Effects(o["otherwise"], map);
    }

    private static void Trigger(JsonNode? node, RefMap map)
    {
        if (node is not JsonObject o)
        {
            return;
        }

        switch (Text(o["type"]))
        {
            case "sceneOpened":
                Set(o, "scene", RefKind.Scene, map);
                break;
            case "puzzleSolved":
            case "codeEntered":
                Set(o, "puzzle", RefKind.Puzzle, map);
                break;
            case "itemUsed":
                Set(o, "item", RefKind.Item, map);
                if (o["on"] is JsonObject on)
                {
                    Set(on, "puzzle", RefKind.Puzzle, map);
                    Set(on, "scene", RefKind.Scene, map);
                }

                break;
        }
    }

    public static void Condition(JsonNode? node, RefMap map)
    {
        if (node is not JsonObject o)
        {
            return;
        }

        switch (Text(o["type"]))
        {
            case "all":
            case "any":
                if (o["of"] is JsonArray list)
                {
                    foreach (var inner in list)
                    {
                        Condition(inner, map);
                    }
                }

                break;
            case "not":
                Condition(o["of"], map);
                break;
            case "state":
            case "elapsed":
                StateRef(o["ref"], map);
                break;
            case "hasItem":
                Set(o, "item", RefKind.Item, map);
                Holder(o["by"], map);
                break;
            case "characterAttribute":
            case "isCharacter":
                Set(o, "character", RefKind.Character, map);
                break;
            case "previousScene":
                Set(o, "scene", RefKind.Scene, map);
                break;
            case "characterAt":
                Set(o, "character", RefKind.Character, map);
                Set(o, "scene", RefKind.Scene, map);
                break;
        }
    }

    private static void Effects(JsonNode? node, RefMap map)
    {
        if (node is not JsonArray effects)
        {
            return;
        }

        foreach (var effect in effects.OfType<JsonObject>())
        {
            switch (Text(effect["type"]))
            {
                case "setState":
                case "changeState":
                case "startCooldown":
                    StateRef(effect["ref"], map);
                    break;
                case "grantItem":
                    Set(effect, "item", RefKind.Item, map);
                    Set(effect, "character", RefKind.Character, map);
                    break;
                case "consumeItem":
                    Set(effect, "item", RefKind.Item, map);
                    Holder(effect["from"], map);
                    break;
                case "moveItem":
                    Set(effect, "item", RefKind.Item, map);
                    Holder(effect["from"], map);
                    Holder(effect["to"], map);
                    break;
                case "createItem":
                    Set(effect, "item", RefKind.Item, map);
                    Holder(effect["at"], map);
                    break;
                case "moveCharacter":
                    Set(effect, "character", RefKind.Character, map);
                    Set(effect, "scene", RefKind.Scene, map);
                    break;
                case "reveal":
                    Set(effect, "character", RefKind.Character, map);
                    break;
            }
        }
    }

    public static void StateRef(JsonNode? node, RefMap map)
    {
        if (node is not JsonObject o)
        {
            return;
        }

        switch (Text(o["scope"]))
        {
            case "hunt":
                Set(o, "name", RefKind.StateName, map);
                break;
            case "scene":
                Set(o, "id", RefKind.Scene, map);
                Set(o, "name", RefKind.ScopedState, map);
                break;
            case "item":
                Set(o, "id", RefKind.Item, map);
                Set(o, "name", RefKind.ScopedState, map);
                break;
            case "character":
                Set(o, "id", RefKind.Character, map);
                Set(o, "name", RefKind.ScopedState, map);
                break;
            case "puzzle":
                Set(o, "id", RefKind.Puzzle, map);
                Set(o, "name", RefKind.ScopedState, map);
                break;
        }
    }

    private static void Holder(JsonNode? node, RefMap map)
    {
        // "currentCharacter" and "currentScene" are text and point at nothing; the other form is an object.
        if (node is JsonObject o)
        {
            Set(o, "character", RefKind.Character, map);
            Set(o, "scene", RefKind.Scene, map);
        }
    }

    // ---- Blocks ----

    /// <summary>
    /// Every block of a layout, with the blocks inside containers, as objects. With <paramref name="ids"/> the block ids
    /// are mapped as puzzle ids; the <c>visibleWhen</c> conditions are always walked.
    /// </summary>
    public static void Blocks(JsonNode? blocks, RefMap map, bool ids = true)
    {
        if (blocks is not JsonArray list)
        {
            return;
        }

        foreach (var block in list.OfType<JsonObject>())
        {
            if (ids)
            {
                Set(block, "id", RefKind.Puzzle, map);
            }

            Condition(block["visibleWhen"], map);
            if (block["children"] is JsonObject areas)
            {
                foreach (var area in areas)
                {
                    Blocks(area.Value, map, ids);
                }
            }
        }
    }

    /// <summary>The setup blocks of a scene: only the pieces of a QR code point at anything (a scene).</summary>
    public static void SetupBlocks(JsonNode? blocks, RefMap map)
    {
        if (blocks is not JsonArray list)
        {
            return;
        }

        foreach (var block in list.OfType<JsonObject>())
        {
            if (Text(block["type"]) == QrPieces.Type && block["config"] is JsonObject config)
            {
                Set(config, "scene", RefKind.PiecesScene, map);
            }

            // The blocks inside a columns block.
            if (block["children"] is JsonObject areas)
            {
                foreach (var area in areas)
                {
                    SetupBlocks(area.Value, map);
                }
            }
        }
    }

    /// <summary>The blocks of a layout, containers included, that have a <c>visibleWhen</c>: the block id and the condition.</summary>
    public static IEnumerable<(string BlockId, JsonNode Condition)> VisibleWhens(JsonNode? blocks)
    {
        if (blocks is not JsonArray list)
        {
            yield break;
        }

        foreach (var block in list.OfType<JsonObject>())
        {
            if (block["visibleWhen"] is { } condition && Text(block["id"]) is { } id)
            {
                yield return (id, condition);
            }

            if (block["children"] is JsonObject areas)
            {
                foreach (var area in areas)
                {
                    foreach (var nested in VisibleWhens(area.Value))
                    {
                        yield return nested;
                    }
                }
            }
        }
    }

    // ---- Items and roles ----

    public static void Items(JsonNode? items, RefMap map)
    {
        if (items is not JsonArray list)
        {
            return;
        }

        foreach (var item in list.OfType<JsonObject>())
        {
            Set(item, "id", RefKind.Item, map);
            if (item["start"] is JsonArray places)
            {
                foreach (var place in places.OfType<JsonObject>())
                {
                    Set(place, "scene", RefKind.Scene, map);
                    Set(place, "character", RefKind.Character, map);
                }
            }
        }
    }

    public static void Characters(JsonNode? characters, RefMap map)
    {
        if (characters is not JsonArray list)
        {
            return;
        }

        foreach (var character in list.OfType<JsonObject>())
        {
            Set(character, "id", RefKind.Character, map);
            Set(character, "startScene", RefKind.Scene, map);
        }
    }

    // ---- Collecting ----

    /// <summary>Every id the walk visits, by kind, without changing anything.</summary>
    public static List<(RefKind Kind, string Id)> Collect(Action<RefMap> walk)
    {
        var found = new List<(RefKind, string)>();
        walk((kind, id) =>
        {
            found.Add((kind, id));
            return id;
        });
        return found;
    }
}

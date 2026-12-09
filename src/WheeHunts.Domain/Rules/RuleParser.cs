using System.Globalization;
using System.Text.Json;

namespace WheeHunts.Domain.Rules;

/// <summary>A rule document that is not valid. <see cref="Path"/> points at the offending JSON location.</summary>
public sealed class RuleParseException(string code, string path, string message) : Exception($"{path}: {message}")
{
    public string Code { get; } = code;

    public string Path { get; } = path;
}

/// <summary>A strict reader over a JSON object: unknown properties are errors, so typos never pass silently.</summary>
internal sealed class Obj
{
    private readonly JsonElement _element;
    private readonly HashSet<string> _read = new(StringComparer.Ordinal);

    private Obj(JsonElement element, string path)
    {
        _element = element;
        Path = path;
    }

    public string Path { get; }

    public static Obj Of(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Object
            ? new Obj(element, path)
            : throw new RuleParseException("rules.expected-object", path, "Expected a JSON object.");

    public static IReadOnlyList<JsonElement> Array(JsonElement element, string path) =>
        element.ValueKind == JsonValueKind.Array
            ? element.EnumerateArray().ToList()
            : throw new RuleParseException("rules.expected-array", path, "Expected a JSON array.");

    public IEnumerable<JsonProperty> Properties()
    {
        foreach (var p in _element.EnumerateObject())
        {
            _read.Add(p.Name);
            yield return p;
        }
    }

    public bool Has(string name) => _element.TryGetProperty(name, out _);

    public JsonElement? Get(string name)
    {
        _read.Add(name);
        return _element.TryGetProperty(name, out var v) ? v : null;
    }

    public JsonElement Required(string name) =>
        Get(name) ?? throw new RuleParseException("rules.missing-property", $"{Path}.{name}", "This property is required.");

    public string String(string name) =>
        OptionalString(name) ?? throw new RuleParseException("rules.missing-property", $"{Path}.{name}", "This property is required.");

    /// <summary>
    /// A required text that may still be empty: for fields of a plan that is saved unfinished (the answer of a code
    /// word the author has not decided yet). The property must be there and be text.
    /// </summary>
    public string DraftString(string name)
    {
        var v = Required(name);
        return v.ValueKind == JsonValueKind.String
            ? v.GetString()!
            : throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", "Expected a text.");
    }

    public string? OptionalString(string name)
    {
        if (Get(name) is not { } v) return null;
        if (v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString()))
        {
            throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", "Expected a non-empty string.");
        }

        return v.GetString();
    }

    public bool OptionalBool(string name, bool fallback)
    {
        if (Get(name) is not { } v) return fallback;
        if (v.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", "Expected true or false.");
        }

        return v.GetBoolean();
    }

    public int? OptionalInt(string name, int min)
    {
        if (Get(name) is not { } v) return null;
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n < min)
        {
            throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", $"Expected an integer of at least {min}.");
        }

        return n;
    }

    public decimal Decimal(string name)
    {
        var v = Required(name);
        return v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)
            ? d
            : throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", "Expected a number.");
    }

    public double Number(string name, double min)
    {
        var v = Required(name);
        return v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && d >= min
            ? d
            : throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", $"Expected a number of at least {min}.");
    }

    public DateTimeOffset? OptionalTime(string name)
    {
        var s = OptionalString(name);
        if (s is null) return null;
        return TryTime(s, out var t)
            ? t
            : throw new RuleParseException("rules.invalid-value", $"{Path}.{name}", "Expected an ISO 8601 date and time.");
    }

    public DateTimeOffset Time(string name) =>
        OptionalTime(name) ?? throw new RuleParseException("rules.missing-property", $"{Path}.{name}", "This property is required.");

    public static bool TryTime(string s, out DateTimeOffset t) =>
        DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.RoundtripKind, out t);

    public Obj Object(string name) => Of(Required(name), $"{Path}.{name}");

    /// <summary>Rejects any property that was never read.</summary>
    public void Finish()
    {
        foreach (var p in _element.EnumerateObject())
        {
            if (!_read.Contains(p.Name))
            {
                throw new RuleParseException("rules.unknown-property", $"{Path}.{p.Name}", "Unknown property.");
            }
        }
    }
}

/// <summary>
/// Turns rule JSON into the typed model. All JSON is strict (unknown types and properties are errors)
/// and every error carries the path of the offending element, so authors and the editor can point at it.
/// </summary>
public static class RuleParser
{
    public static RuleSet ParseRuleSet(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return ParseRuleSet(doc.RootElement);
    }

    public static RuleSet ParseRuleSet(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);

        var defaults = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (o.Get("stateDefaults") is { } defs)
        {
            var list = Obj.Array(defs, $"{path}.stateDefaults");
            for (var i = 0; i < list.Count; i++)
            {
                var d = Obj.Of(list[i], $"{path}.stateDefaults[{i}]");
                defaults[ParseStateRef(d.Object("ref")).DefaultKey()] = d.Required("value").Clone();
                d.Finish();
            }
        }

        var characters = new Dictionary<string, IReadOnlyDictionary<string, JsonElement>>(StringComparer.Ordinal);
        if (o.Get("characters") is { } chars)
        {
            foreach (var c in Obj.Of(chars, $"{path}.characters").Properties())
            {
                var attrs = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var a in Obj.Of(c.Value, $"{path}.characters.{c.Name}").Properties()) attrs[a.Name] = a.Value.Clone();
                characters[c.Name] = attrs;
            }
        }

        var interactions = new List<Interaction>();
        if (o.Get("interactions") is { } ints)
        {
            var list = Obj.Array(ints, $"{path}.interactions");
            for (var i = 0; i < list.Count; i++)
            {
                var interaction = ParseInteraction(list[i], $"{path}.interactions[{i}]");
                if (interactions.Any(x => x.Id == interaction.Id))
                {
                    throw new RuleParseException("rules.duplicate-interaction", $"{path}.interactions[{i}].id", $"Interaction id '{interaction.Id}' is used twice.");
                }

                interactions.Add(interaction);
            }
        }

        o.Finish();
        return new RuleSet(interactions, defaults, characters);
    }

    public static Interaction ParseInteraction(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);
        var id = o.String("id");
        var on = ParseTrigger(o.Required("on"), $"{path}.on");
        var when = o.Get("when") is { } w ? ParseCondition(w, $"{path}.when") : null;
        var effects = ParseEffects(o, "effects", path);
        var otherwise = ParseEffects(o, "otherwise", path);
        o.Finish();
        return new Interaction(id, on, when, effects, otherwise);
    }

    private static IReadOnlyList<Effect> ParseEffects(Obj o, string name, string path)
    {
        if (o.Get(name) is not { } element) return [];
        var list = Obj.Array(element, $"{path}.{name}");
        return list.Select((e, i) => ParseEffect(e, $"{path}.{name}[{i}]")).ToList();
    }

    // ---- Triggers ----

    public static Trigger ParseTrigger(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);
        var type = o.String("type");
        Trigger trigger = type switch
        {
            "sceneOpened" => new SceneOpenedTrigger(o.OptionalString("scene")),
            "puzzleSolved" => new PuzzleSolvedTrigger(o.OptionalString("puzzle")),
            "itemUsed" => new ItemUsedTrigger(o.String("item"), o.Get("on") is { } on ? ParseUseTarget(on, $"{path}.on") : null),
            "codeEntered" => new CodeEnteredTrigger(o.OptionalString("puzzle"), o.OptionalString("code")),
            "timeEvent" => new TimeEventTrigger(o.String("name")),
            _ => throw UnknownType(path, type, "sceneOpened, puzzleSolved, itemUsed, codeEntered, timeEvent"),
        };
        o.Finish();
        return trigger;
    }

    private static UseTarget ParseUseTarget(JsonElement element, string path)
    {
        var o = Obj.Of(element, path);
        var puzzle = o.OptionalString("puzzle");
        var scene = o.OptionalString("scene");
        o.Finish();
        if ((puzzle is null) == (scene is null))
        {
            throw new RuleParseException("rules.invalid-value", path, "Give exactly one of 'puzzle' or 'scene'.");
        }

        return puzzle is not null ? new UseTarget(UseTargetKind.Puzzle, puzzle) : new UseTarget(UseTargetKind.Scene, scene!);
    }

    // ---- Conditions ----

    public static Condition ParseCondition(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return ParseCondition(doc.RootElement);
    }

    public static Condition ParseCondition(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);
        var type = o.String("type");
        Condition condition = type switch
        {
            "all" => new AllCondition(ParseConditions(o, path)),
            "any" => new AnyCondition(ParseConditions(o, path)),
            "not" => new NotCondition(ParseCondition(o.Required("of"), $"{path}.of")),
            "state" => new StateCondition(ParseStateRef(o.Object("ref")), ParseOp(o), o.Required("value").Clone()),
            "hasItem" => new HasItemCondition(o.String("item"), o.OptionalInt("count", 1) ?? 1,
                o.Get("by") is { } by ? ParseHolder(by, $"{path}.by") : Holder.CurrentCharacter),
            "characterAttribute" => new CharacterAttributeCondition(o.OptionalString("character"), o.String("attribute"), ParseOp(o), o.Required("value").Clone()),
            "previousScene" => new PreviousSceneCondition(o.String("scene")),
            "characterAt" => new CharacterAtCondition(o.OptionalString("character"), o.OptionalString("scene"), o.OptionalBool("current", false)),
            "isCharacter" => new IsCharacterCondition(o.String("character")),
            "dateWindow" => ParseDateWindow(o, path),
            "elapsed" => new ElapsedCondition(ParseStateRef(o.Object("ref")), o.Number("seconds", 0)),
            "secretPresented" => new SecretPresentedCondition(o.String("secret")),
            _ => throw UnknownType(path, type, "all, any, not, state, hasItem, characterAttribute, previousScene, characterAt, isCharacter, dateWindow, elapsed, secretPresented"),
        };
        o.Finish();
        return condition;
    }

    private static IReadOnlyList<Condition> ParseConditions(Obj o, string path)
    {
        var list = Obj.Array(o.Required("of"), $"{path}.of");
        return list.Select((e, i) => ParseCondition(e, $"{path}.of[{i}]")).ToList();
    }

    private static DateWindowCondition ParseDateWindow(Obj o, string path)
    {
        var notBefore = o.OptionalTime("notBefore");
        var notAfter = o.OptionalTime("notAfter");
        if (notBefore is null && notAfter is null)
        {
            throw new RuleParseException("rules.invalid-value", path, "Give 'notBefore', 'notAfter' or both.");
        }

        if (notBefore > notAfter)
        {
            throw new RuleParseException("rules.invalid-value", path, "'notBefore' is later than 'notAfter', so the window is empty.");
        }

        return new DateWindowCondition(notBefore, notAfter);
    }

    private static CompareOp ParseOp(Obj o)
    {
        var op = o.OptionalString("op") ?? "eq";
        return op switch
        {
            "eq" => CompareOp.Eq,
            "ne" => CompareOp.Ne,
            "gt" => CompareOp.Gt,
            "gte" => CompareOp.Gte,
            "lt" => CompareOp.Lt,
            "lte" => CompareOp.Lte,
            _ => throw new RuleParseException("rules.invalid-value", $"{o.Path}.op", $"Unknown operator '{op}'. Use eq, ne, gt, gte, lt or lte."),
        };
    }

    // ---- Effects ----

    public static Effect ParseEffect(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);
        var type = o.String("type");
        Effect effect = type switch
        {
            "setState" => new SetStateEffect(ParseStateRef(o.Object("ref")), o.Required("value").Clone()),
            "changeState" => new ChangeStateEffect(ParseStateRef(o.Object("ref")), o.Decimal("by")),
            "startCooldown" => new StartCooldownEffect(ParseStateRef(o.Object("ref"))),
            "grantItem" => new GrantItemEffect(o.String("item"), o.OptionalInt("count", 1) ?? 1, o.OptionalString("character")),
            "consumeItem" => new ConsumeItemEffect(o.String("item"), o.OptionalInt("count", 1) ?? 1,
                o.Get("from") is { } f ? ParseHolder(f, $"{path}.from") : Holder.CurrentCharacter),
            "moveItem" => new MoveItemEffect(o.String("item"), o.OptionalInt("count", 1) ?? 1,
                ParseHolder(o.Required("from"), $"{path}.from"), ParseHolder(o.Required("to"), $"{path}.to")),
            "createItem" => new CreateItemEffect(o.String("item"), o.OptionalInt("count", 1) ?? 1,
                o.Get("at") is { } at ? ParseHolder(at, $"{path}.at") : Holder.CurrentScene),
            "moveCharacter" => new MoveCharacterEffect(o.OptionalString("character"), o.String("scene")),
            "reveal" => ParseReveal(o, path),
            _ => throw UnknownType(path, type, "setState, changeState, startCooldown, grantItem, consumeItem, moveItem, createItem, moveCharacter, reveal"),
        };
        o.Finish();
        return effect;
    }

    private static RevealEffect ParseReveal(Obj o, string path)
    {
        var kind = o.String("kind");
        var parsed = kind switch
        {
            "text" => RevealKind.Text,
            "image" => RevealKind.Image,
            "letter" => RevealKind.Letter,
            "qr" => RevealKind.Qr,
            "freeText" => RevealKind.FreeText,
            "ciphertext" => RevealKind.Ciphertext,
            _ => throw new RuleParseException("rules.invalid-value", $"{path}.kind", $"Unknown reveal kind '{kind}'. Use text, image, letter, qr, freeText or ciphertext."),
        };
        return new RevealEffect(parsed, o.OptionalString("content"), o.OptionalInt("seconds", 1), o.OptionalString("character"));
    }

    // ---- Shared pieces ----

    private static StateRef ParseStateRef(Obj o)
    {
        var scopeName = o.String("scope");
        var scope = scopeName switch
        {
            "hunt" => StateScope.Hunt,
            "scene" => StateScope.Scene,
            "item" => StateScope.Item,
            "character" => StateScope.Character,
            "puzzle" => StateScope.Puzzle,
            _ => throw new RuleParseException("rules.invalid-value", $"{o.Path}.scope", $"Unknown scope '{scopeName}'. Use hunt, scene, item, character or puzzle."),
        };
        var id = o.OptionalString("id");
        var name = o.String("name");
        o.Finish();

        if (name.Contains('/'))
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.name", "A state name cannot contain '/'.");
        }

        if (scope == StateScope.Hunt && id is not null)
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.id", "Hunt-level state has no id.");
        }

        if (scope is StateScope.Item or StateScope.Puzzle && id is null)
        {
            throw new RuleParseException("rules.missing-property", $"{o.Path}.id", $"A {scopeName} state needs an id.");
        }

        if (id is not null && id.Contains('/'))
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.id", "An id cannot contain '/'.");
        }

        return new StateRef(scope, id, name);
    }

    private static Holder ParseHolder(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() switch
            {
                "currentCharacter" => Holder.CurrentCharacter,
                "currentScene" => Holder.CurrentScene,
                var other => throw new RuleParseException("rules.invalid-value", path, $"Unknown holder '{other}'. Use \"currentCharacter\", \"currentScene\", {{\"character\":id}} or {{\"scene\":id}}."),
            };
        }

        var o = Obj.Of(element, path);
        var character = o.OptionalString("character");
        var scene = o.OptionalString("scene");
        o.Finish();
        if ((character is null) == (scene is null))
        {
            throw new RuleParseException("rules.invalid-value", path, "Give exactly one of 'character' or 'scene'.");
        }

        return character is not null ? new Holder(HolderKind.Character, character) : new Holder(HolderKind.Scene, scene);
    }

    private static RuleParseException UnknownType(string path, string type, string known) =>
        new("rules.unknown-type", $"{path}.type", $"Unknown type '{type}'. Known types: {known}.");

    // ---- Events ----

    public static SessionEvent ParseEvent(JsonElement element, string path = "$")
    {
        var o = Obj.Of(element, path);
        var type = o.String("type");
        var now = o.Time("now");
        var character = o.OptionalString("character");
        SessionEvent ev = type switch
        {
            "sceneOpened" => new SceneOpenedEvent(now, character, o.String("scene")),
            "puzzleSolved" => new PuzzleSolvedEvent(now, character, o.String("puzzle")),
            "itemUsed" => new ItemUsedEvent(now, character, o.String("item"), ParseUseTarget(o.Required("on"), $"{path}.on")),
            "codeEntered" => new CodeEnteredEvent(now, character, o.OptionalString("puzzle"), o.String("code")),
            "timeEvent" => new TimeEvent(now, o.String("name")),
            _ => throw UnknownType(path, type, "sceneOpened, puzzleSolved, itemUsed, codeEntered, timeEvent"),
        };
        o.Finish();
        return ev;
    }
}

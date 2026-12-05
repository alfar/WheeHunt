using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Rules;

internal static class JsonValues
{
    public static readonly JsonElement Null = JsonSerializer.SerializeToElement<object?>(null);

    public static JsonElement Of(decimal value) => JsonSerializer.SerializeToElement(value);

    public static JsonElement Of(string value) => JsonSerializer.SerializeToElement(value);

    public static bool TryNumber(JsonElement e, out decimal value)
    {
        value = 0;
        return e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out value);
    }

    /// <summary>Numbers compare by value (1 equals 1.0); everything else structurally.</summary>
    public static bool AreEqual(JsonElement a, JsonElement b)
    {
        if (TryNumber(a, out var x) && TryNumber(b, out var y)) return x == y;
        if (a.ValueKind != b.ValueKind) return false;

        return a.ValueKind switch
        {
            JsonValueKind.String => string.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal),
            JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null or JsonValueKind.Undefined => true,
            _ => JsonNode.DeepEquals(JsonNode.Parse(a.GetRawText()), JsonNode.Parse(b.GetRawText())),
        };
    }
}

/// <summary>
/// Normalises typed codes so players are not punished for case, spacing or accents (e becomes e, u-umlaut
/// becomes u). The Danish letters ae, o-slash and a-ring are kept as they are: they are letters in their
/// own right, not accented variants.
/// </summary>
public static class CodeNormaliser
{
    public static string Normalise(string input)
    {
        var sb = new StringBuilder(input.Length);
        var pendingSpace = false;

        foreach (var ch in input.Normalize(NormalizationForm.FormC).ToLowerInvariant())
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = sb.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                sb.Append(' ');
                pendingSpace = false;
            }

            if (ch is 'æ' or 'ø' or 'å')
            {
                sb.Append(ch);
                continue;
            }

            foreach (var part in ch.ToString().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(part) != UnicodeCategory.NonSpacingMark) sb.Append(part);
            }
        }

        return sb.ToString();
    }
}

/// <summary>One node of the "why is this locked?" explanation: what was checked, and whether it held.</summary>
public sealed record Explanation(bool Passed, string Kind, string Description, IReadOnlyList<Explanation> Children)
{
    public static Explanation Leaf(bool passed, string kind, string description) => new(passed, kind, description, []);

    /// <summary>The individual checks that failed and explain why the whole thing failed.</summary>
    public IEnumerable<Explanation> FailedLeaves()
    {
        if (Passed) yield break;
        if (Children.Count == 0 || Kind == "not")
        {
            yield return this;
            yield break;
        }

        foreach (var leaf in Children.SelectMany(c => c.FailedLeaves())) yield return leaf;
    }
}

/// <summary>Everything a condition needs to know about the moment it is evaluated.</summary>
public sealed class EvaluationContext(RuleSet rules, SessionState state, string? characterId, DateTimeOffset now)
{
    public RuleSet Rules { get; } = rules;

    public SessionState State { get; } = state;

    /// <summary>The Character the evaluation is for; null when none is involved (a time event).</summary>
    public string? CharacterId { get; } = characterId;

    public DateTimeOffset Now { get; } = now;

    public string? CurrentScene =>
        CharacterId is not null && State.CharacterScenes.TryGetValue(CharacterId, out var scene) ? scene : null;

    /// <summary>A State's value: what was set, else the declared default (exact key, then wildcard), else null.</summary>
    public JsonElement ReadState(string key)
    {
        if (State.Values.TryGetValue(key, out var value)) return value;
        if (Rules.StateDefaults.TryGetValue(key, out var exact)) return exact;

        var parts = key.Split('/');
        if (parts.Length == 3 && Rules.StateDefaults.TryGetValue($"{parts[0]}/*/{parts[2]}", out var wildcard)) return wildcard;

        return JsonValues.Null;
    }
}

/// <summary>Evaluates conditions and says why they hold or do not. Pure: it reads state and never changes it.</summary>
public static class ConditionEvaluator
{
    public static Explanation Evaluate(Condition condition, EvaluationContext ctx) => condition switch
    {
        AllCondition c => Group(c.Of, ctx, "all", "all of", all: true),
        AnyCondition c => Group(c.Of, ctx, "any", "any of", all: false),
        NotCondition c => Not(c, ctx),
        StateCondition c => EvaluateState(c, ctx),
        HasItemCondition c => EvaluateHasItem(c, ctx),
        CharacterAttributeCondition c => EvaluateAttribute(c, ctx),
        PreviousSceneCondition c => EvaluatePreviousScene(c, ctx),
        CharacterAtCondition c => EvaluateCharacterAt(c, ctx),
        IsCharacterCondition c => Explanation.Leaf(
            ctx.CharacterId == c.Character, "isCharacter",
            $"the current character is {(ctx.CharacterId is null ? "nobody" : $"'{ctx.CharacterId}'")}; needs '{c.Character}'"),
        DateWindowCondition c => EvaluateDateWindow(c, ctx),
        ElapsedCondition c => EvaluateElapsed(c, ctx),
        SecretPresentedCondition c => Explanation.Leaf(
            ctx.State.PresentedSecrets.Contains(c.Secret), "secretPresented",
            $"secret '{c.Secret}' has {(ctx.State.PresentedSecrets.Contains(c.Secret) ? "" : "not ")}been presented"),
        _ => throw new NotSupportedException($"Unknown condition {condition.GetType().Name}."),
    };

    // Every child is evaluated (no short-circuit) so the inspector can show all that went wrong at once.
    private static Explanation Group(IReadOnlyList<Condition> children, EvaluationContext ctx, string kind, string label, bool all)
    {
        var results = children.Select(c => Evaluate(c, ctx)).ToList();
        var passed = all ? results.All(r => r.Passed) : results.Any(r => r.Passed);
        return new Explanation(passed, kind, $"{label} {results.Count} conditions", results);
    }

    private static Explanation Not(NotCondition c, EvaluationContext ctx)
    {
        var inner = Evaluate(c.Inner, ctx);
        return new Explanation(!inner.Passed, "not", $"not ({inner.Description})", [inner]);
    }

    private static Explanation EvaluateState(StateCondition c, EvaluationContext ctx)
    {
        var key = c.Ref.Resolve(ctx.CharacterId, ctx.CurrentScene);
        if (key is null) return Explanation.Leaf(false, "state", $"state '{c.Ref.Name}' ({c.Ref.Scope}) cannot be resolved: no current {c.Ref.Scope.ToString().ToLowerInvariant()}");

        return Compare("state", $"state {key}", ctx.ReadState(key), c.Op, c.Value);
    }

    private static Explanation EvaluateAttribute(CharacterAttributeCondition c, EvaluationContext ctx)
    {
        var character = c.Character ?? ctx.CharacterId;
        if (character is null) return Explanation.Leaf(false, "characterAttribute", $"attribute '{c.Attribute}' cannot be checked: no current character");

        var actual = ctx.Rules.CharacterAttributes.TryGetValue(character, out var attrs) && attrs.TryGetValue(c.Attribute, out var v)
            ? v
            : JsonValues.Null;
        return Compare("characterAttribute", $"character {character} attribute {c.Attribute}", actual, c.Op, c.Value);
    }

    private static Explanation Compare(string kind, string subject, JsonElement actual, CompareOp op, JsonElement expected)
    {
        bool passed;
        if (op is CompareOp.Eq or CompareOp.Ne)
        {
            passed = JsonValues.AreEqual(actual, expected) == (op == CompareOp.Eq);
        }
        else if (JsonValues.TryNumber(actual, out var a) && JsonValues.TryNumber(expected, out var e))
        {
            passed = op switch
            {
                CompareOp.Gt => a > e,
                CompareOp.Gte => a >= e,
                CompareOp.Lt => a < e,
                _ => a <= e,
            };
        }
        else
        {
            return Explanation.Leaf(false, kind, $"{subject} is {actual.GetRawText()}, which cannot be compared with {op.ToString().ToLowerInvariant()} {expected.GetRawText()} (both must be numbers)");
        }

        return Explanation.Leaf(passed, kind, $"{subject} is {actual.GetRawText()}; needs {op.ToString().ToLowerInvariant()} {expected.GetRawText()}");
    }

    private static Explanation EvaluateHasItem(HasItemCondition c, EvaluationContext ctx)
    {
        var holder = c.By.Resolve(ctx.CharacterId, ctx.CurrentScene);
        if (holder is null) return Explanation.Leaf(false, "hasItem", $"item '{c.Item}' cannot be checked: no current {c.By.Kind.ToString().ToLowerInvariant()}");

        var have = ctx.State.CountOf(holder, c.Item);
        return Explanation.Leaf(have >= c.Count, "hasItem", $"{holder} has {have} x '{c.Item}'; needs {c.Count}");
    }

    private static Explanation EvaluatePreviousScene(PreviousSceneCondition c, EvaluationContext ctx)
    {
        string? previous = null;
        var known = ctx.CharacterId is not null && ctx.State.PreviousScenes.TryGetValue(ctx.CharacterId, out previous);
        return Explanation.Leaf(known && previous == c.Scene, "previousScene",
            $"previous scene is {(known ? $"'{previous}'" : "unknown")}; needs '{c.Scene}'");
    }

    private static Explanation EvaluateCharacterAt(CharacterAtCondition c, EvaluationContext ctx)
    {
        var scene = c.Scene ?? ctx.CurrentScene;
        if (scene is null) return Explanation.Leaf(false, "characterAt", "cannot check who is here: no current scene");

        if (c.Current)
        {
            if (ctx.CharacterId is null) return Explanation.Leaf(false, "characterAt", "cannot check the current character: there is none");
            if (c.Character is not null && c.Character != ctx.CharacterId)
            {
                return Explanation.Leaf(false, "characterAt", $"the current character is '{ctx.CharacterId}', not '{c.Character}'");
            }

            var here = ctx.State.CharacterScenes.GetValueOrDefault(ctx.CharacterId);
            return Explanation.Leaf(here == scene, "characterAt", $"the current character '{ctx.CharacterId}' is at {(here is null ? "nowhere" : $"'{here}'")}; needs '{scene}'");
        }

        if (c.Character is not null)
        {
            var at = ctx.State.CharacterScenes.GetValueOrDefault(c.Character);
            return Explanation.Leaf(at == scene, "characterAt", $"character '{c.Character}' is at {(at is null ? "nowhere" : $"'{at}'")}; needs '{scene}'");
        }

        var others = ctx.State.CharacterScenes.Where(p => p.Value == scene && p.Key != ctx.CharacterId).Select(p => p.Key).Order(StringComparer.Ordinal).ToList();
        return Explanation.Leaf(others.Count > 0, "characterAt",
            others.Count > 0 ? $"other character(s) at '{scene}': {string.Join(", ", others)}" : $"no other character is at '{scene}'");
    }

    private static Explanation EvaluateDateWindow(DateWindowCondition c, EvaluationContext ctx)
    {
        var tooEarly = c.NotBefore is { } before && ctx.Now < before;
        var tooLate = c.NotAfter is { } after && ctx.Now > after;
        var description = tooEarly ? $"not open before {c.NotBefore:O}; it is {ctx.Now:O}"
            : tooLate ? $"closed after {c.NotAfter:O}; it is {ctx.Now:O}"
            : $"{ctx.Now:O} is inside the window";
        return Explanation.Leaf(!tooEarly && !tooLate, "dateWindow", description);
    }

    private static Explanation EvaluateElapsed(ElapsedCondition c, EvaluationContext ctx)
    {
        var key = c.Ref.Resolve(ctx.CharacterId, ctx.CurrentScene);
        if (key is null) return Explanation.Leaf(false, "elapsed", $"state '{c.Ref.Name}' cannot be resolved: no current {c.Ref.Scope.ToString().ToLowerInvariant()}");

        var value = ctx.ReadState(key);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return Explanation.Leaf(true, "elapsed", $"{key} was never started; nothing to wait for");
        }

        if (value.ValueKind != JsonValueKind.String || !Obj.TryTime(value.GetString()!, out var started))
        {
            return Explanation.Leaf(false, "elapsed", $"{key} is {value.GetRawText()}, which is not a timestamp");
        }

        var elapsed = (ctx.Now - started).TotalSeconds;
        var remaining = Math.Max(0, c.Seconds - elapsed);
        return Explanation.Leaf(elapsed >= c.Seconds, "elapsed",
            string.Create(CultureInfo.InvariantCulture, $"{key}: {elapsed:0.#}s since start; needs {c.Seconds:0.#}s ({remaining:0.#}s to go)"));
    }
}

using System.Globalization;
using System.Text.Json;

namespace WheeHunts.Domain.Rules;

/// <summary>Content for the player app produced by a reveal effect.</summary>
public sealed record Reveal(string InteractionId, RevealKind Kind, string? Content, int? Seconds, string? Character);

public enum OutcomeKind
{
    /// <summary>The conditions held and the effects ran.</summary>
    Fired,

    /// <summary>The trigger matched but the conditions did not hold; the otherwise effects ran (if any).</summary>
    Blocked,
}

/// <summary>What happened to one Interaction whose trigger matched, with the reason.</summary>
public sealed record InteractionOutcome(string InteractionId, OutcomeKind Kind, Explanation Explanation);

public sealed record EvaluationResult(
    SessionState State,
    IReadOnlyList<InteractionOutcome> Outcomes,
    IReadOnlyList<Reveal> Reveals,
    IReadOnlyList<string> Warnings)
{
    public IEnumerable<string> Fired => Outcomes.Where(o => o.Kind == OutcomeKind.Fired).Select(o => o.InteractionId);

    public IEnumerable<string> Blocked => Outcomes.Where(o => o.Kind == OutcomeKind.Blocked).Select(o => o.InteractionId);
}

/// <summary>Why one Interaction would or would not run for a given state, regardless of its trigger.</summary>
public sealed record InteractionInspection(string InteractionId, Explanation Explanation);

/// <summary>
/// Evaluates Interactions against a Session state. Pure and deterministic: the clock arrives with the
/// event, nothing is random, and the input state is never modified (a changed copy is returned).
/// Interactions whose trigger matches run in the order they are declared, each seeing the changes of the
/// ones before it. An author mistake at run time (consuming an item that is not there) never throws; it
/// becomes a warning.
/// </summary>
public static class RulesEngine
{
    public static EvaluationResult Handle(RuleSet rules, SessionState state, SessionEvent ev)
    {
        var next = state.Clone();
        if (ev is SceneOpenedEvent opened && ev.CharacterId is { } who)
        {
            next.PlaceCharacter(who, opened.Scene);
        }

        var ctx = new EvaluationContext(rules, next, ev.CharacterId, ev.Now);
        var outcomes = new List<InteractionOutcome>();
        var reveals = new List<Reveal>();
        var warnings = new List<string>();

        foreach (var interaction in rules.Interactions.Where(i => Matches(i.On, ev)))
        {
            var explanation = interaction.When is null
                ? Explanation.Leaf(true, "always", "no conditions")
                : ConditionEvaluator.Evaluate(interaction.When, ctx);

            var effects = explanation.Passed ? interaction.Effects : interaction.Otherwise;
            foreach (var effect in effects)
            {
                Apply(effect, interaction.Id, ctx, reveals, warnings);
            }

            outcomes.Add(new InteractionOutcome(interaction.Id, explanation.Passed ? OutcomeKind.Fired : OutcomeKind.Blocked, explanation));
        }

        return new EvaluationResult(next, outcomes, reveals, warnings);
    }

    /// <summary>
    /// The "why is this locked?" inspector: for every Interaction, whether its conditions hold for this
    /// Character in this state, with the full reasoning. Triggers are ignored, so authors can ask about
    /// something that has not been triggered yet.
    /// </summary>
    public static IReadOnlyList<InteractionInspection> Inspect(
        RuleSet rules, SessionState state, string? characterId, DateTimeOffset now)
    {
        var ctx = new EvaluationContext(rules, state, characterId, now);
        return rules.Interactions
            .Select(i => new InteractionInspection(
                i.Id,
                i.When is null ? Explanation.Leaf(true, "always", "no conditions") : ConditionEvaluator.Evaluate(i.When, ctx)))
            .ToList();
    }

    public static bool Matches(Trigger trigger, SessionEvent ev) => (trigger, ev) switch
    {
        (SceneOpenedTrigger t, SceneOpenedEvent e) => t.Scene is null || t.Scene == e.Scene,
        (PuzzleSolvedTrigger t, PuzzleSolvedEvent e) => t.Puzzle is null || t.Puzzle == e.Puzzle,
        (ItemUsedTrigger t, ItemUsedEvent e) => t.Item == e.Item && (t.On is null || t.On == e.On),
        (CodeEnteredTrigger t, CodeEnteredEvent e) =>
            (t.Puzzle is null || t.Puzzle == e.Puzzle)
            && (t.Code is null || CodeNormaliser.Normalise(t.Code) == CodeNormaliser.Normalise(e.Code)),
        (TimeEventTrigger t, TimeEvent e) => t.Name == e.Name,
        _ => false,
    };

    private static void Apply(Effect effect, string interactionId, EvaluationContext ctx, List<Reveal> reveals, List<string> warnings)
    {
        var state = ctx.State;
        var character = ctx.CharacterId;

        void Warn(string message) => warnings.Add($"{interactionId}: {message}");

        string? Key(StateRef r)
        {
            var key = r.Resolve(character, ctx.CurrentScene);
            if (key is null) Warn($"state '{r.Name}' ({r.Scope}) skipped: no current {r.Scope.ToString().ToLowerInvariant()}");
            return key;
        }

        string? HolderKey(Holder h)
        {
            var key = h.Resolve(character, ctx.CurrentScene);
            if (key is null) Warn($"{h.Kind.ToString().ToLowerInvariant()} holder skipped: none is current");
            return key;
        }

        switch (effect)
        {
            case SetStateEffect e when Key(e.Ref) is { } key:
                state.Values[key] = e.Value;
                break;

            case ChangeStateEffect e when Key(e.Ref) is { } key:
                var current = ctx.ReadState(key);
                if (current.ValueKind == JsonValueKind.Null) current = JsonValues.Of(0m);
                if (JsonValues.TryNumber(current, out var number))
                {
                    state.Values[key] = JsonValues.Of(number + e.By);
                }
                else
                {
                    Warn($"changeState on {key} skipped: its value {current.GetRawText()} is not a number");
                }

                break;

            case StartCooldownEffect e when Key(e.Ref) is { } key:
                state.Values[key] = JsonValues.Of(ctx.Now.ToString("O", CultureInfo.InvariantCulture));
                break;

            case GrantItemEffect e:
                var recipient = e.Character ?? character;
                if (recipient is null) Warn($"grant of '{e.Item}' skipped: no character to give it to");
                else state.Add($"character/{recipient}", e.Item, e.Count);
                break;

            case ConsumeItemEffect e when HolderKey(e.From) is { } from:
                var consumed = state.Remove(from, e.Item, e.Count);
                if (consumed < e.Count) Warn($"consume {e.Count} x '{e.Item}' from {from}: only {consumed} were there");
                break;

            case MoveItemEffect e when HolderKey(e.From) is { } from && HolderKey(e.To) is { } to:
                var moved = state.Remove(from, e.Item, e.Count);
                if (moved < e.Count) Warn($"move {e.Count} x '{e.Item}' from {from}: only {moved} were there");
                if (moved > 0) state.Add(to, e.Item, moved);
                break;

            case CreateItemEffect e when HolderKey(e.At) is { } at:
                state.Add(at, e.Item, e.Count);
                break;

            case MoveCharacterEffect e:
                var mover = e.Character ?? character;
                if (mover is null) Warn($"move to '{e.Scene}' skipped: no character to move");
                else state.PlaceCharacter(mover, e.Scene);
                break;

            case RevealEffect e:
                reveals.Add(new Reveal(interactionId, e.Kind, e.Content, e.Seconds, e.Character));
                break;
        }
    }
}

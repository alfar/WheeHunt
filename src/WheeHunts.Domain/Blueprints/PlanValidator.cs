using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// One thing the author may want to look at. <see cref="Code"/> is stable and the editor words it in the author's
/// language; <see cref="Subject"/> is the id of the scene, connection or item it is about.
/// </summary>
public sealed record ValidationIssue(
    string Severity, string Code, string? Subject = null, IReadOnlyDictionary<string, string>? Parameters = null)
{
    public const string Error = "error";
    public const string Warning = "warning";
}

/// <summary>
/// The plan validator (design document section 3.6): finds mistakes that would only show up when the hunt is
/// played. It only warns about what it is sure of. Free-form rules can do almost anything, so "this can never happen"
/// is only said when nothing in the plan could make it happen. For a <see cref="Hunts.Hunt"/> it also lists what is
/// still to do before the hunt can be played (an empty image, a code word with no answer); a
/// <see cref="Blueprint"/> may stay unfinished, so it never reports those.
/// </summary>
public static class PlanValidator
{
    public static IReadOnlyList<ValidationIssue> Validate(Plan plan)
    {
        var issues = new List<ValidationIssue>();
        if (plan.Scenes.Count == 0)
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "plan.empty"));
            return issues;
        }

        if (plan.StartSceneId is not { } start || plan.Scenes.All(s => s.Id != start))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Error, "plan.no-start-scene"));
        }

        var rules = plan.Rules;
        UnreachableScenes(plan, issues);
        UnsatisfiableLocks(plan, rules, issues);
        UnknownItems(plan, rules, issues);
        UnknownPuzzlesAndScenes(plan, rules, issues);
        TimeEvents(rules, issues);

        if (plan is Hunts.Hunt hunt)
        {
            Unfinished(hunt, issues);
            QrPiecesHandedOut(hunt, issues);
        }

        return issues;
    }

    /// <summary>
    /// A scene's QR code that is cut into pieces is only useful when every piece is handed out somewhere in the hunt: the
    /// handout blocks that cut the same scene's code are put together, and a piece none of them hands out is reported once
    /// per scene. Blocks that cut one code into different numbers of pieces cannot be put together, which is reported too.
    /// </summary>
    private static void QrPiecesHandedOut(Hunts.Hunt hunt, List<ValidationIssue> issues)
    {
        var bySceneCut = hunt.Scenes
            .SelectMany(s => s.SetupBlocks.Flatten().Where(b => b.Type == QrPieces.Type))
            .Select(b => QrPieces.Read(b.Config))
            .Where(c => c.Scene is { } scene && hunt.Scenes.Any(s => s.Id == scene))
            .GroupBy(c => c.Scene!.Value);

        foreach (var group in bySceneCut)
        {
            var subject = group.Key.ToString();
            var counts = group.Select(c => c.Pieces).Distinct().ToList();
            if (counts.Count > 1)
            {
                issues.Add(new ValidationIssue(ValidationIssue.Warning, "qrpieces.pieces.differ", subject));
                continue;
            }

            var handedOut = group.SelectMany(c => c.Parts).ToHashSet();
            var missing = Enumerable.Range(1, counts[0]).Where(p => !handedOut.Contains(p)).ToList();
            if (missing.Count > 0)
            {
                issues.Add(new ValidationIssue(
                    ValidationIssue.Warning,
                    "qrpieces.part.unobtainable",
                    subject,
                    new Dictionary<string, string> { ["scene"] = subject, ["parts"] = string.Join(", ", missing) }));
            }
        }
    }

    /// <summary>
    /// Whether the hunt still has something to fill in. Starting a game from the QR code is refused while it has.
    /// </summary>
    public static bool IsUnfinished(Plan plan) => plan is Hunts.Hunt hunt && Unfinished(hunt, []);

    // ---- What is still to do before the hunt can be played ----

    /// <summary>
    /// One issue per empty required field, in scene order. <see cref="ValidationIssue.Subject"/> is the block id and
    /// the parameters name the scene and the field, so the editor can jump to it. Returns whether there were any.
    /// </summary>
    private static bool Unfinished(Hunts.Hunt hunt, List<ValidationIssue> issues)
    {
        var found = false;
        foreach (var scene in hunt.Scenes)
        {
            foreach (var block in scene.Blocks.Flatten())
            {
                if (Puzzles.BlockTypes.Find(block.Type) is not { } type)
                {
                    continue;
                }

                foreach (var field in type.Missing(block.Config))
                {
                    found = true;
                    issues.Add(new ValidationIssue(
                        ValidationIssue.Warning,
                        "hunt.field.missing",
                        block.Id,
                        new Dictionary<string, string> { ["scene"] = scene.Id.ToString(), ["field"] = field }));
                }
            }
        }

        // Generated handouts (a chess diagram, ...): each says which of its fields are still empty.
        foreach (var scene in hunt.Scenes)
        {
            foreach (var block in scene.SetupBlocks.Flatten())
            {
                if (HandoutTypes.Find(block.Type) is not { } handout)
                {
                    continue;
                }

                foreach (var field in handout.Missing(block.Config))
                {
                    found = true;
                    issues.Add(new ValidationIssue(
                        ValidationIssue.Warning,
                        "hunt.field.missing",
                        block.Id,
                        new Dictionary<string, string> { ["scene"] = scene.Id.ToString(), ["field"] = field }));
                }
            }
        }

        // The pieces of a QR code: the scene it is cut from, and which pieces to hand out. A scene that is gone counts as not chosen.
        foreach (var scene in hunt.Scenes)
        {
            foreach (var block in scene.SetupBlocks.Flatten().Where(b => b.Type == QrPieces.Type))
            {
                var config = QrPieces.Read(block.Config);
                var fields = QrPieces.Missing(config).ToList();
                if (config.Scene is { } cut && hunt.Scenes.All(s => s.Id != cut) && !fields.Contains("scene"))
                {
                    fields.Insert(0, "scene");
                }

                foreach (var field in fields)
                {
                    found = true;
                    issues.Add(new ValidationIssue(
                        ValidationIssue.Warning,
                        "hunt.field.missing",
                        block.Id,
                        new Dictionary<string, string> { ["scene"] = scene.Id.ToString(), ["field"] = field }));
                }
            }
        }

        // With several roles to choose from, the start scene is where the players choose, so it needs the picker.
        if (hunt.Characters.Count(c => c.StartScene is null) > 1 && hunt.StartSceneId is { } startId
            && hunt.Scenes.FirstOrDefault(s => s.Id == startId) is { } startScene
            && !startScene.Blocks.Flatten().Any(b => b.Type == "character-picker"))
        {
            found = true;
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "hunt.start.no-role-picker", startId.ToString()));
        }

        return found;
    }

    // ---- Rules that point at a puzzle or scene that is not there ----

    /// <summary>
    /// Rules name puzzles (block ids) and scenes. After a block or scene is deleted or renamed such a rule silently
    /// never matches, so the validator points at it.
    /// </summary>
    private static void UnknownPuzzlesAndScenes(Plan blueprint, RuleSet rules, List<ValidationIssue> issues)
    {
        var puzzles = blueprint.Scenes.SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var scenes = blueprint.Scenes.Select(s => s.Id.ToString()).ToHashSet(StringComparer.Ordinal);
        var usedPuzzles = new SortedSet<string>(StringComparer.Ordinal);
        var usedScenes = new SortedSet<string>(StringComparer.Ordinal);

        void Collect(Condition? condition)
        {
            foreach (var (kind, id) in ReferencesIn(condition))
            {
                (kind == Reference.Puzzle ? usedPuzzles : usedScenes).Add(id);
            }
        }

        foreach (var interaction in rules.Interactions)
        {
            switch (interaction.On)
            {
                case SceneOpenedTrigger { Scene: { } scene }: usedScenes.Add(scene); break;
                case PuzzleSolvedTrigger { Puzzle: { } puzzle }: usedPuzzles.Add(puzzle); break;
                case CodeEnteredTrigger { Puzzle: { } puzzle }: usedPuzzles.Add(puzzle); break;
                case ItemUsedTrigger { On: { Kind: UseTargetKind.Puzzle } on }: usedPuzzles.Add(on.Id); break;
                case ItemUsedTrigger { On: { Kind: UseTargetKind.Scene } on }: usedScenes.Add(on.Id); break;
            }

            Collect(interaction.When);
            foreach (var effect in interaction.Effects.Concat(interaction.Otherwise))
            {
                if (effect is MoveCharacterEffect move) usedScenes.Add(move.Scene);
            }
        }

        foreach (var connection in blueprint.Connections)
        {
            Collect(connection.UnlockWhen);
        }

        foreach (var id in usedPuzzles.Where(id => !puzzles.Contains(id)))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "rule.puzzle.unknown", id));
        }

        foreach (var id in usedScenes.Where(id => !scenes.Contains(id)))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "rule.scene.unknown", id));
        }
    }

    private enum Reference { Puzzle, Scene }

    private static IEnumerable<(Reference Kind, string Id)> ReferencesIn(Condition? condition)
    {
        switch (condition)
        {
            case AllCondition c:
                foreach (var r in c.Of.SelectMany(ReferencesIn)) yield return r;
                break;
            case AnyCondition c:
                foreach (var r in c.Of.SelectMany(ReferencesIn)) yield return r;
                break;
            case NotCondition c:
                foreach (var r in ReferencesIn(c.Inner)) yield return r;
                break;
            case StateCondition { Ref: { Id: { } id } stateRef }:
                if (stateRef.Scope == StateScope.Puzzle) yield return (Reference.Puzzle, id);
                else if (stateRef.Scope == StateScope.Scene) yield return (Reference.Scene, id);
                break;
            case PreviousSceneCondition c:
                yield return (Reference.Scene, c.Scene);
                break;
            case CharacterAtCondition { Scene: { } scene }:
                yield return (Reference.Scene, scene);
                break;
        }
    }

    // ---- Timers nothing fires ----

    /// <summary>
    /// A game has no clock that raises time events yet, so a rule that waits for one never runs. (A date window or a
    /// cooldown in a condition does work: those are read when something else happens.)
    /// </summary>
    private static void TimeEvents(RuleSet rules, List<ValidationIssue> issues)
    {
        foreach (var interaction in rules.Interactions.Where(i => i.On is TimeEventTrigger))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "rule.time-event.unsupported", interaction.Id));
        }
    }

    // ---- Scenes nobody can get to ----

    /// <summary>
    /// A Scene with an enforced connection pointing at it can only be entered through a connection. It cannot be
    /// reached if no Scene that is open to everyone (nothing enforced points at it) leads to it, however far along the
    /// connections. Rules can still move a Character there, so this is a warning.
    /// </summary>
    private static void UnreachableScenes(Plan blueprint, List<ValidationIssue> issues)
    {
        var gated = blueprint.Connections.Where(c => c.Enforced).Select(c => c.ToSceneId).ToHashSet();
        var reached = blueprint.Scenes.Where(s => !gated.Contains(s.Id) || s.Id == blueprint.StartSceneId).Select(s => s.Id).ToHashSet();
        var queue = new Queue<Guid>(reached);
        while (queue.TryDequeue(out var scene))
        {
            foreach (var next in blueprint.Connections.Where(c => c.FromSceneId == scene).Select(c => c.ToSceneId))
            {
                if (reached.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        foreach (var scene in blueprint.Scenes.Where(s => !reached.Contains(s.Id)))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "scene.unreachable", scene.Id.ToString()));
        }
    }

    // ---- Locks that can never open ----

    private static void UnsatisfiableLocks(Plan blueprint, RuleSet rules, List<ValidationIssue> issues)
    {
        var facts = new Facts(blueprint, rules);
        foreach (var connection in blueprint.Connections.Where(c => c.Enforced && c.UnlockWhen is not null))
        {
            if (!CanEverHold(connection.UnlockWhen!, facts))
            {
                issues.Add(new ValidationIssue(
                    ValidationIssue.Warning, "connection.lock.unsatisfiable", connection.Id.ToString(),
                    new Dictionary<string, string> { ["from"] = connection.FromSceneId.ToString(), ["to"] = connection.ToSceneId.ToString() }));
            }
        }
    }

    /// <summary>What the rules can bring about, to tell a condition that can never be true from one that merely is not yet.</summary>
    private sealed class Facts
    {
        public readonly Dictionary<(StateScope, string), List<JsonElement>> Written = [];
        public readonly HashSet<(StateScope, string)> Counted = [];
        public readonly Dictionary<(StateScope, string), List<JsonElement>> Defaults = [];
        public readonly HashSet<string> ItemsThatCanAppear = new(StringComparer.Ordinal);
        public readonly HashSet<string> PuzzleIds;

        public Facts(Plan blueprint, RuleSet rules)
        {
            PuzzleIds = blueprint.Scenes.SelectMany(s => s.Blocks.Flatten()).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var item in blueprint.Items.Where(i => i.Start.Count > 0))
            {
                ItemsThatCanAppear.Add(item.Id);
            }

            foreach (var (key, value) in rules.StateDefaults)
            {
                var parts = key.Split('/');
                if (parts.Length >= 2 && Enum.TryParse<StateScope>(parts[0], ignoreCase: true, out var scope))
                {
                    Add(Defaults, (scope, parts[^1]), value);
                }
            }

            foreach (var effect in rules.Interactions.SelectMany(i => i.Effects.Concat(i.Otherwise)))
            {
                switch (effect)
                {
                    case SetStateEffect e: Add(Written, (e.Ref.Scope, e.Ref.Name), e.Value); break;
                    case ChangeStateEffect e: Counted.Add((e.Ref.Scope, e.Ref.Name)); break;
                    case StartCooldownEffect e: Counted.Add((e.Ref.Scope, e.Ref.Name)); break;
                    case GrantItemEffect e: ItemsThatCanAppear.Add(e.Item); break;
                    case CreateItemEffect e: ItemsThatCanAppear.Add(e.Item); break;
                    case MoveItemEffect e: ItemsThatCanAppear.Add(e.Item); break;
                }
            }
        }

        private static void Add(Dictionary<(StateScope, string), List<JsonElement>> into, (StateScope, string) key, JsonElement value)
        {
            if (!into.TryGetValue(key, out var list)) into[key] = list = [];
            list.Add(value);
        }
    }

    /// <summary>False only when nothing the plan can do makes the condition true. When unsure, true.</summary>
    private static bool CanEverHold(Condition condition, Facts facts) => condition switch
    {
        AllCondition c => c.Of.All(child => CanEverHold(child, facts)),
        AnyCondition c => c.Of.Any(child => CanEverHold(child, facts)),
        HasItemCondition c => facts.ItemsThatCanAppear.Contains(c.Item),
        StateCondition c => StateCanHold(c, facts),
        _ => true, // not, attributes, previous scene, positions, dates, cooldowns and secrets: not judged
    };

    private static bool StateCanHold(StateCondition c, Facts facts)
    {
        var key = (c.Ref.Scope, c.Ref.Name);

        // A number that rules add to or a time they stamp can be anything.
        if (facts.Counted.Contains(key))
        {
            return true;
        }

        // The game itself writes a puzzle's state (solved, and the rounds of a multi-step puzzle).
        if (c.Ref.Scope == StateScope.Puzzle)
        {
            if (c.Ref.Name != "solved") return true;
            if (c.Ref.Id is null ? facts.PuzzleIds.Count == 0 : !facts.PuzzleIds.Contains(c.Ref.Id)) return false;
            return StateValueCanHold(c, [JsonSerializer.SerializeToElement(true), JsonValues.Null], facts, key);
        }

        // A State that was never set reads its default, or null.
        return StateValueCanHold(c, [JsonValues.Null], facts, key);
    }

    private static bool StateValueCanHold(StateCondition c, IEnumerable<JsonElement> baseline, Facts facts, (StateScope, string) key)
    {
        var candidates = baseline
            .Concat(facts.Defaults.GetValueOrDefault(key) ?? [])
            .Concat(facts.Written.GetValueOrDefault(key) ?? []);
        return candidates.Any(value => Holds(value, c.Op, c.Value));
    }

    private static bool Holds(JsonElement actual, CompareOp op, JsonElement expected)
    {
        if (op is CompareOp.Eq or CompareOp.Ne)
        {
            return JsonValues.AreEqual(actual, expected) == (op == CompareOp.Eq);
        }

        if (JsonValues.TryNumber(actual, out var a) && JsonValues.TryNumber(expected, out var e))
        {
            return op switch { CompareOp.Gt => a > e, CompareOp.Gte => a >= e, CompareOp.Lt => a < e, _ => a <= e };
        }

        return false;
    }

    // ---- Items nobody defined ----

    /// <summary>
    /// Rules refer to items by id and may use an id that is not defined (it then shows its id as its name). That is
    /// usually a typo, so the validator points at it.
    /// </summary>
    private static void UnknownItems(Plan blueprint, RuleSet rules, List<ValidationIssue> issues)
    {
        var defined = blueprint.Items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var used = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var interaction in rules.Interactions)
        {
            if (interaction.On is ItemUsedTrigger trigger) used.Add(trigger.Item);
            foreach (var effect in interaction.Effects.Concat(interaction.Otherwise))
            {
                switch (effect)
                {
                    case GrantItemEffect e: used.Add(e.Item); break;
                    case ConsumeItemEffect e: used.Add(e.Item); break;
                    case MoveItemEffect e: used.Add(e.Item); break;
                    case CreateItemEffect e: used.Add(e.Item); break;
                }
            }

            foreach (var item in ItemsIn(interaction.When)) used.Add(item);
        }

        foreach (var connection in blueprint.Connections)
        {
            foreach (var item in ItemsIn(connection.UnlockWhen)) used.Add(item);
        }

        foreach (var id in used.Where(id => !defined.Contains(id)))
        {
            issues.Add(new ValidationIssue(ValidationIssue.Warning, "item.unknown", id));
        }
    }

    private static IEnumerable<string> ItemsIn(Condition? condition) => condition switch
    {
        null => [],
        HasItemCondition c => [c.Item],
        AllCondition c => c.Of.SelectMany(ItemsIn),
        AnyCondition c => c.Of.SelectMany(ItemsIn),
        NotCondition c => ItemsIn(c.Inner),
        _ => [],
    };
}

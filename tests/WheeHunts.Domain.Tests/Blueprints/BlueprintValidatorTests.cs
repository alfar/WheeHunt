using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Tests.Play;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The Blueprint validator only says what it is sure of: a scene nobody can reach, a lock that nothing in the plan can
/// ever open, an item that is used but not defined. When rules could make it work, it stays quiet.
/// </summary>
public class BlueprintValidatorTests
{
    private static string State(string name, string value, string op = "eq", string scope = "hunt") =>
        $$"""{ "type": "state", "ref": { "scope": "{{scope}}", "name": "{{name}}" }, "op": "{{op}}", "value": {{value}} }""";

    private static string SetState(string name, string value) =>
        $$"""{ "type": "setState", "ref": { "scope": "hunt", "name": "{{name}}" }, "value": {{value}} }""";

    private static string Rule(string effects, string id = "r") =>
        $$"""{ "id": "{{id}}", "on": { "type": "puzzleSolved" }, "effects": [ {{effects}} ] }""";

    private static (Blueprint Blueprint, Scene A, Scene B) TwoScenes(string? lock_, string? rules = null, string? items = null)
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        var a = bp.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = bp.AddScene("B", null, SceneMedium.Virtual, null, T0);
        bp.Connect(a.Id, b.Id, enforced: true, T0, lock_ is null ? null : J(lock_));
        if (rules is not null) bp.SetRules(J($$"""{ "interactions": [ {{rules}} ] }"""), T0);
        if (items is not null) bp.SetItems(J(items), T0);
        return (bp, a, b);
    }

    private static string[] Codes(Blueprint bp) => BlueprintValidator.Validate(bp).Select(i => i.Code).ToArray();

    // --- the plan as a whole ---

    [Fact]
    public void A_plan_without_scenes_says_so_and_nothing_else()
    {
        var issue = Assert.Single(BlueprintValidator.Validate(Blueprint.Create(Owner, "X", null, null, T0)));

        Assert.Equal(("blueprint.empty", ValidationIssue.Warning), (issue.Code, issue.Severity));
    }

    [Fact]
    public void A_simple_plan_has_nothing_to_report_once_its_items_are_defined()
    {
        var f = new PlayFixtures();

        // The fixture's rules hand out a "key" that the plan never defines.
        var issue = Assert.Single(BlueprintValidator.Validate(f.Blueprint));
        Assert.Equal(("item.unknown", "key"), (issue.Code, issue.Subject));

        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key" } ]"""), T0);
        Assert.Empty(BlueprintValidator.Validate(f.Blueprint));
    }

    // --- scenes nobody can reach ---

    [Fact]
    public void A_scene_behind_enforced_connections_that_start_nowhere_open_is_unreachable()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        var a = bp.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = bp.AddScene("B", null, SceneMedium.Virtual, null, T0);
        var c = bp.AddScene("C", null, SceneMedium.Virtual, null, T0);
        bp.Connect(b.Id, c.Id, enforced: true, T0); // B and C only lead to each other
        bp.Connect(c.Id, b.Id, enforced: true, T0);

        var issues = BlueprintValidator.Validate(bp);

        Assert.Equal(new[] { b.Id.ToString(), c.Id.ToString() }.Order(), issues.Where(i => i.Code == "scene.unreachable").Select(i => i.Subject!).Order());
        Assert.DoesNotContain(issues, i => i.Subject == a.Id.ToString());
    }

    [Fact]
    public void A_chain_of_enforced_connections_from_the_start_is_fine()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        var a = bp.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = bp.AddScene("B", null, SceneMedium.Virtual, null, T0);
        var c = bp.AddScene("C", null, SceneMedium.Virtual, null, T0);
        bp.Connect(a.Id, b.Id, enforced: true, T0);
        bp.Connect(b.Id, c.Id, enforced: true, T0);

        Assert.Empty(BlueprintValidator.Validate(bp));
    }

    [Fact]
    public void A_scene_is_reachable_through_a_scene_that_anyone_can_open()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        bp.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var free = bp.AddScene("Free", null, SceneMedium.Virtual, null, T0); // nothing enforced points at it
        var gated = bp.AddScene("Gated", null, SceneMedium.Virtual, null, T0);
        bp.Connect(free.Id, gated.Id, enforced: true, T0);

        Assert.Empty(BlueprintValidator.Validate(bp));
    }

    [Fact]
    public void Scenes_that_are_not_connected_at_all_are_fine_because_a_card_can_be_scanned_any_time()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        bp.AddScene("A", null, SceneMedium.Virtual, null, T0);
        bp.AddScene("B", null, SceneMedium.Virtual, null, T0);

        Assert.Empty(BlueprintValidator.Validate(bp));
    }

    // --- locks that can never open ---

    [Fact]
    public void A_lock_on_a_state_nothing_ever_sets_is_unsatisfiable()
    {
        var (bp, a, b) = TwoScenes(State("door", "true"));

        var issue = Assert.Single(BlueprintValidator.Validate(bp), i => i.Code == "connection.lock.unsatisfiable");

        Assert.Equal(bp.Connections.Single().Id.ToString(), issue.Subject);
        Assert.Equal((a.Id.ToString(), b.Id.ToString()), (issue.Parameters!["from"], issue.Parameters["to"]));
    }

    [Fact]
    public void A_lock_on_a_state_a_rule_sets_to_that_value_is_fine_and_one_set_to_another_value_is_not()
    {
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(State("door", "true"), Rule(SetState("door", "true"))).Blueprint));
        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes(State("door", "true"), Rule(SetState("door", "false"))).Blueprint));
    }

    [Fact]
    public void A_default_can_satisfy_a_lock_on_its_own()
    {
        var (bp, _, _) = TwoScenes(State("door", "true"));
        bp.SetRules(J("""{ "stateDefaults": [ { "ref": { "scope": "hunt", "name": "door" }, "value": true } ] }"""), T0);

        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(bp));
    }

    [Fact]
    public void A_state_that_is_never_set_reads_as_nothing_so_not_equal_to_a_value_is_satisfied_from_the_start()
    {
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(State("door", "true", op: "ne")).Blueprint));
    }

    [Fact]
    public void A_number_rules_add_to_is_never_judged()
    {
        var count = Rule("""{ "type": "changeState", "ref": { "scope": "hunt", "name": "score" }, "by": 1 }""");

        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(State("score", "5", op: "gte"), count).Blueprint));
    }

    [Fact]
    public void A_lock_on_a_number_nothing_sets_is_unsatisfiable_because_nothing_is_not_a_number()
    {
        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes(State("score", "5", op: "gte")).Blueprint));
    }

    [Fact]
    public void A_lock_on_an_item_nothing_can_create_is_unsatisfiable_and_one_a_rule_can_is_fine()
    {
        var hasKey = """{ "type": "hasItem", "item": "key" }""";

        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes(hasKey).Blueprint));
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(hasKey, Rule("""{ "type": "grantItem", "item": "key" }""")).Blueprint));
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(hasKey, Rule("""{ "type": "createItem", "item": "key" }""")).Blueprint));
    }

    [Fact]
    public void An_item_that_starts_somewhere_can_satisfy_a_lock()
    {
        var (bp, a, _) = TwoScenes("""{ "type": "hasItem", "item": "key" }""", items: null);
        bp.SetItems(J($$"""[ { "id": "key", "name": "Key", "start": [ { "scene": "{{a.Id}}" } ] } ]"""), T0);

        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(bp));
    }

    [Fact]
    public void All_needs_every_part_possible_and_any_needs_one()
    {
        var never = State("door", "true");
        var fine = State("other", "true");
        var rules = Rule(SetState("other", "true"));

        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes($$"""{ "type": "all", "of": [ {{never}}, {{fine}} ] }""", rules).Blueprint));
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes($$"""{ "type": "any", "of": [ {{never}}, {{fine}} ] }""", rules).Blueprint));
        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes($$"""{ "type": "any", "of": [ {{never}} ] }""", rules).Blueprint));
        Assert.Contains("connection.lock.unsatisfiable", Codes(TwoScenes("""{ "type": "any", "of": [] }""", rules).Blueprint));
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes("""{ "type": "all", "of": [] }""", rules).Blueprint));
    }

    [Fact]
    public void A_lock_on_a_puzzle_is_fine_when_the_puzzle_exists_and_unsatisfiable_when_it_does_not()
    {
        var (bp, a, _) = TwoScenes(State("solved", "true", scope: "puzzle").Replace("\"scope\": \"puzzle\"", "\"scope\": \"puzzle\", \"id\": \"gate\""));
        Assert.Contains("connection.lock.unsatisfiable", Codes(bp)); // there is no puzzle called gate

        bp.SetSceneBlocks(a.Id, J("""[ { "id": "gate", "type": "code-word", "config": { "answer": "SESAM" } } ]"""), T0);
        Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(bp));
    }

    [Fact]
    public void Conditions_the_validator_cannot_judge_are_left_alone()
    {
        foreach (var condition in new[]
        {
            """{ "type": "characterAttribute", "attribute": "role", "value": "thief" }""",
            """{ "type": "previousScene", "scene": "x" }""",
            """{ "type": "secretPresented", "secret": "code" }""",
            $$"""{ "type": "not", "of": {{State("door", "true")}} }""",
        })
        {
            Assert.DoesNotContain("connection.lock.unsatisfiable", Codes(TwoScenes(condition).Blueprint));
        }
    }

    [Fact]
    public void Only_locks_are_judged_so_an_enforced_connection_without_a_condition_is_fine()
    {
        Assert.Empty(BlueprintValidator.Validate(TwoScenes(null).Blueprint));
    }

    // --- items that are used but not defined ---

    [Fact]
    public void An_item_rules_use_but_the_plan_does_not_define_is_reported_once_and_in_order()
    {
        var (bp, _, _) = TwoScenes(null, string.Join(",",
            Rule("""{ "type": "grantItem", "item": "zebra" }, { "type": "grantItem", "item": "apple" }""", "r1"),
            Rule("""{ "type": "consumeItem", "item": "apple" }""", "r2"),
            """{ "id": "r3", "on": { "type": "itemUsed", "item": "mango" }, "effects": [] }"""));

        var unknown = BlueprintValidator.Validate(bp).Where(i => i.Code == "item.unknown").Select(i => i.Subject).ToArray();

        Assert.Equal(["apple", "mango", "zebra"], unknown);
    }

    [Fact]
    public void Defined_items_are_not_reported_wherever_they_are_used()
    {
        var (bp, _, _) = TwoScenes(
            """{ "type": "hasItem", "item": "key" }""",
            Rule("""{ "type": "grantItem", "item": "key" }"""),
            """[ { "id": "key", "name": "Key" } ]""");

        Assert.Empty(BlueprintValidator.Validate(bp));
    }

    // --- puzzles and scenes rules point at ---

    private static (string Code, string? Subject)[] Unknown(Blueprint bp) =>
        BlueprintValidator.Validate(bp)
            .Where(i => i.Code is "rule.puzzle.unknown" or "rule.scene.unknown")
            .Select(i => (i.Code, i.Subject))
            .ToArray();

    [Fact]
    public void A_rule_or_lock_that_names_a_puzzle_that_is_not_there_is_reported()
    {
        var (bp, a, _) = TwoScenes(
            """{ "type": "state", "ref": { "scope": "puzzle", "id": "gone-lock", "name": "solved" }, "value": true }""",
            """{ "id": "r", "on": { "type": "puzzleSolved", "puzzle": "gone-trigger" }, "effects": [] }""");
        bp.SetSceneBlocks(a.Id, J("""[ { "id": "real", "type": "code-word", "config": { "answer": "X" } } ]"""), T0);

        Assert.Equal(
            [("rule.puzzle.unknown", "gone-lock"), ("rule.puzzle.unknown", "gone-trigger")],
            Unknown(bp).OrderBy(u => u.Subject, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void A_puzzle_inside_a_container_counts_as_there()
    {
        var (bp, a, _) = TwoScenes(null, """{ "id": "r", "on": { "type": "codeEntered", "puzzle": "inner" }, "effects": [] }""");
        bp.SetSceneBlocks(a.Id, J("""
            [ { "id": "outer", "type": "box", "config": {}, "children": {
                "default": [ { "id": "inner", "type": "code-word", "config": { "answer": "X" } } ] } } ]
            """), T0);

        Assert.Empty(Unknown(bp));
    }

    [Fact]
    public void A_scene_that_rules_name_but_the_plan_lacks_is_reported_wherever_it_is_named()
    {
        var (bp, _, _) = TwoScenes(
            """{ "type": "previousScene", "scene": "no-lock-scene" }""",
            string.Join(",",
                """{ "id": "r1", "on": { "type": "sceneOpened", "scene": "no-trigger-scene" }, "effects": [] }""",
                """{ "id": "r2", "on": { "type": "puzzleSolved" }, "effects": [ { "type": "moveCharacter", "scene": "no-move-scene" } ] }""",
                """{ "id": "r3", "on": { "type": "puzzleSolved" }, "when": { "type": "characterAt", "scene": "no-at-scene" }, "effects": [] }"""));

        var scenes = Unknown(bp).Select(u => u.Subject).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(["no-at-scene", "no-lock-scene", "no-move-scene", "no-trigger-scene"], scenes);
    }

    [Fact]
    public void Rules_that_name_real_puzzles_and_scenes_are_not_reported()
    {
        var f = new PlayFixtures();

        Assert.Empty(Unknown(f.Blueprint));
    }

    // --- timers ---

    [Fact]
    public void A_rule_that_waits_for_a_time_event_is_reported_because_nothing_fires_one()
    {
        var (bp, _, _) = TwoScenes(null, """{ "id": "later", "on": { "type": "timeEvent", "name": "tick" }, "effects": [] }""");

        var issue = Assert.Single(BlueprintValidator.Validate(bp));

        Assert.Equal(("rule.time-event.unsupported", "later", ValidationIssue.Warning), (issue.Code, issue.Subject, issue.Severity));
    }

    [Fact]
    public void An_item_that_only_an_unlock_condition_asks_for_is_reported_too()
    {
        var (bp, _, _) = TwoScenes("""{ "type": "hasItem", "item": "ghost" }""", Rule("""{ "type": "grantItem", "item": "ghost" }"""));

        var issue = Assert.Single(BlueprintValidator.Validate(bp));

        Assert.Equal(("item.unknown", "ghost"), (issue.Code, issue.Subject));
    }
}

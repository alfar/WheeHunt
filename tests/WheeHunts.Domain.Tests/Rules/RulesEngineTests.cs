using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Tests.Rules;

/// <summary>Properties of the engine that the data-driven vectors do not express.</summary>
public class RulesEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    private static RuleSet Rules(string interactions) =>
        RuleParser.ParseRuleSet($$"""{ "interactions": [ {{interactions}} ] }""");

    private const string Grant = """
        { "id": "grant", "on": { "type": "sceneOpened", "scene": "hall" },
          "effects": [ { "type": "grantItem", "item": "key" },
                       { "type": "setState", "ref": { "scope": "hunt", "name": "x" }, "value": 1 } ] }
        """;

    [Fact]
    public void Handle_never_modifies_the_state_it_is_given()
    {
        var state = new SessionState();
        state.Add("character/c1", "coin", 1);

        var result = RulesEngine.Handle(Rules(Grant), state, new SceneOpenedEvent(Now, "c1", "hall"));

        Assert.Empty(state.Values);
        Assert.Empty(state.CharacterScenes);
        Assert.Equal(0, state.CountOf("character/c1", "key"));
        Assert.Equal(1, result.State.CountOf("character/c1", "key"));
        Assert.NotSame(state, result.State);
    }

    [Fact]
    public void Handle_is_deterministic()
    {
        var rules = Rules(Grant);
        var state = new SessionState();
        var ev = new SceneOpenedEvent(Now, "c1", "hall");

        var a = SessionStateJson.ToJson(RulesEngine.Handle(rules, state, ev).State).ToJsonString();
        var b = SessionStateJson.ToJson(RulesEngine.Handle(rules, state, ev).State).ToJsonString();

        Assert.Equal(a, b);
    }

    [Fact]
    public void Reopening_the_same_scene_keeps_the_previous_scene()
    {
        var state = new SessionState();
        state.PlaceCharacter("c1", "attic");
        var rules = Rules(Grant);

        var once = RulesEngine.Handle(rules, state, new SceneOpenedEvent(Now, "c1", "hall")).State;
        var twice = RulesEngine.Handle(rules, once, new SceneOpenedEvent(Now, "c1", "hall")).State;

        Assert.Equal("attic", twice.PreviousScenes["c1"]);
        Assert.Equal("hall", twice.CharacterScenes["c1"]);
    }

    [Fact]
    public void Engine_does_not_throw_for_author_mistakes_at_run_time()
    {
        var rules = Rules("""
            { "id": "oops", "on": { "type": "timeEvent", "name": "tick" },
              "when": { "type": "elapsed", "ref": { "scope": "character", "name": "x" }, "seconds": 1 },
              "effects": [ { "type": "consumeItem", "item": "ghost" } ],
              "otherwise": [ { "type": "moveCharacter", "scene": "nowhere" } ] }
            """);

        var result = RulesEngine.Handle(rules, new SessionState(), new TimeEvent(Now, "tick"));

        Assert.Equal(["oops"], result.Blocked);
        Assert.Single(result.Warnings);
        Assert.Contains("oops", result.Warnings[0]);
    }

    [Fact]
    public void A_cooldown_blocks_until_it_has_elapsed_with_the_remaining_time_in_the_explanation()
    {
        var rules = Rules("""
            { "id": "node", "on": { "type": "sceneOpened", "scene": "n" },
              "when": { "type": "elapsed", "ref": { "scope": "scene", "name": "seen" }, "seconds": 120 },
              "effects": [ { "type": "startCooldown", "ref": { "scope": "scene", "name": "seen" } } ] }
            """);

        var first = RulesEngine.Handle(rules, new SessionState(), new SceneOpenedEvent(Now, "c1", "n"));
        Assert.Equal(["node"], first.Fired);

        var tooSoon = RulesEngine.Handle(rules, first.State, new SceneOpenedEvent(Now.AddSeconds(87), "c1", "n"));
        var outcome = Assert.Single(tooSoon.Outcomes);
        Assert.Equal(OutcomeKind.Blocked, outcome.Kind);
        Assert.Contains("33s to go", outcome.Explanation.Description);

        var later = RulesEngine.Handle(rules, first.State, new SceneOpenedEvent(Now.AddSeconds(120), "c1", "n"));
        Assert.Equal(["node"], later.Fired);
    }

    [Fact]
    public void Inspector_explains_failures_in_words_and_ignores_triggers()
    {
        var rules = Rules("""
            { "id": "vault", "on": { "type": "timeEvent", "name": "never-happens" },
              "when": { "type": "all", "of": [
                { "type": "state", "ref": { "scope": "hunt", "name": "guard_paid" }, "value": true },
                { "type": "hasItem", "item": "key" } ] } }
            """);
        var state = new SessionState();
        state.Values["hunt/guard_paid"] = JsonSerializer.SerializeToElement(false);

        var inspection = Assert.Single(RulesEngine.Inspect(rules, state, "c1", Now));
        var failed = inspection.Explanation.FailedLeaves().ToList();

        Assert.False(inspection.Explanation.Passed);
        Assert.Equal(["state", "hasItem"], failed.Select(f => f.Kind));
        Assert.Contains("hunt/guard_paid is false", failed[0].Description);
        Assert.Contains("character/c1 has 0 x 'key'; needs 1", failed[1].Description);
    }

    [Fact]
    public void Matches_pairs_only_the_same_kind_of_trigger_and_event()
    {
        Assert.True(RulesEngine.Matches(new TimeEventTrigger("a"), new TimeEvent(Now, "a")));
        Assert.False(RulesEngine.Matches(new TimeEventTrigger("a"), new SceneOpenedEvent(Now, "c", "a")));
        Assert.False(RulesEngine.Matches(new SceneOpenedTrigger("a"), new TimeEvent(Now, "a")));
    }
}

public class SessionStateTests
{
    [Fact]
    public void Json_round_trips_and_is_sorted()
    {
        var state = new SessionState();
        state.Values["hunt/b"] = JsonSerializer.SerializeToElement(2);
        state.Values["hunt/a"] = JsonSerializer.SerializeToElement("x");
        state.Add("character/c1", "log", 2);
        state.PlaceCharacter("c1", "hall");
        state.PlaceCharacter("c1", "attic");
        state.RecordSecret("qr-hall");

        var json = SessionStateJson.ToJson(state).ToJsonString();
        using var doc = JsonDocument.Parse(json);
        var again = SessionStateJson.ToJson(SessionStateJson.Parse(doc.RootElement)).ToJsonString();

        Assert.Equal(json, again);
        Assert.True(json.IndexOf("hunt/a", StringComparison.Ordinal) < json.IndexOf("hunt/b", StringComparison.Ordinal));
    }

    [Fact]
    public void Remove_drops_empty_entries_and_reports_how_many_were_there()
    {
        var state = new SessionState();
        state.Add("character/c1", "log", 2);

        Assert.Equal(2, state.Remove("character/c1", "log", 5));
        Assert.Empty(state.Holdings);
        Assert.Equal(0, state.Remove("character/c1", "log", 1));
    }

    [Fact]
    public void Clone_is_independent_of_the_original()
    {
        var state = new SessionState();
        state.Add("scene/hall", "key", 1);
        var copy = state.Clone();

        copy.Add("scene/hall", "key", 1);
        copy.RecordSecret("s");

        Assert.Equal(1, state.CountOf("scene/hall", "key"));
        Assert.Empty(state.PresentedSecrets);
    }

    [Fact]
    public void Negative_holdings_in_json_are_rejected()
    {
        using var doc = JsonDocument.Parse("""{ "holdings": { "character/c1": { "log": -1 } } }""");
        Assert.Throws<RuleParseException>(() => SessionStateJson.Parse(doc.RootElement));
    }
}

public class CodeNormaliserTests
{
    [Theory]
    [InlineData("  JuleAnd  ", "juleand")]
    [InlineData("Café", "cafe")]
    [InlineData("a   b\tc", "a b c")]
    [InlineData("BÆR", "bær")]
    [InlineData("Ørred", "ørred")]
    [InlineData("Åben", "åben")]
    [InlineData("Müller", "muller")]
    [InlineData("", "")]
    public void Normalises_case_spacing_and_accents_but_keeps_danish_letters(string input, string expected) =>
        Assert.Equal(expected, CodeNormaliser.Normalise(input));

    [Fact]
    public void Decomposed_and_precomposed_input_are_equal()
    {
        // "å" typed as a + combining ring must equal the single character å.
        var decomposed = "å"; // a + combining ring
        var precomposed = "å";
        Assert.NotEqual(decomposed, precomposed);
        Assert.Equal(precomposed, CodeNormaliser.Normalise(decomposed));
        Assert.Equal(precomposed, CodeNormaliser.Normalise(precomposed));
    }
}

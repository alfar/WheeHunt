using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Tests.Rules;

public class RuleParserTests
{
    private static RuleParseException Fails(string json) =>
        Assert.Throws<RuleParseException>(() => RuleParser.ParseRuleSet(json));

    private static string Wrap(string interaction) => $$"""{ "interactions": [ {{interaction}} ] }""";

    [Fact]
    public void Parses_a_complete_interaction_into_the_typed_model()
    {
        var rules = RuleParser.ParseRuleSet(Wrap("""
            { "id": "i1", "on": { "type": "itemUsed", "item": "key", "on": { "puzzle": "door" } },
              "when": { "type": "hasItem", "item": "key", "count": 2, "by": { "character": "thief" } },
              "effects": [ { "type": "grantItem", "item": "gem" } ],
              "otherwise": [ { "type": "reveal", "kind": "qr", "content": "t", "seconds": 3 } ] }
            """));

        var i = Assert.Single(rules.Interactions);
        Assert.Equal(new ItemUsedTrigger("key", new UseTarget(UseTargetKind.Puzzle, "door")), i.On);
        Assert.Equal(new HasItemCondition("key", 2, new Holder(HolderKind.Character, "thief")), i.When);
        Assert.Equal(new GrantItemEffect("gem", 1, null), Assert.Single(i.Effects));
        Assert.Equal(new RevealEffect(RevealKind.Qr, "t", 3, null), Assert.Single(i.Otherwise));
    }

    [Fact]
    public void Parses_the_role_conditions()
    {
        var rules = RuleParser.ParseRuleSet(Wrap("""
            { "id": "i1", "on": { "type": "sceneOpened" },
              "when": { "type": "all", "of": [
                { "type": "characterAt", "character": "thief", "scene": "hall", "current": true },
                { "type": "characterAt", "scene": "hall" },
                { "type": "isCharacter", "character": "priest" } ] } }
            """));

        var all = Assert.IsType<AllCondition>(Assert.Single(rules.Interactions).When);
        Assert.Equal(new CharacterAtCondition("thief", "hall", true), all.Of[0]);
        Assert.Equal(new CharacterAtCondition(null, "hall"), all.Of[1]);
        Assert.Equal(new IsCharacterCondition("priest"), all.Of[2]);
    }

    [Theory]
    [InlineData("""{ "type": "characterAt", "current": "yes" }""", "rules.invalid-value", "$.interactions[0].when.current")]
    [InlineData("""{ "type": "isCharacter" }""", "rules.missing-property", "$.interactions[0].when.character")]
    [InlineData("""{ "type": "isCharacter", "character": "a", "scene": "b" }""", "rules.unknown-property", "$.interactions[0].when.scene")]
    public void Bad_role_conditions_are_reported_with_their_path(string when, string code, string path)
    {
        var e = Fails(Wrap($$"""{ "id": "i1", "on": { "type": "sceneOpened" }, "when": {{when}} }"""));

        Assert.Equal(code, e.Code);
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void Unknown_condition_type_reports_the_path_and_the_known_types()
    {
        var e = Fails(Wrap("""
            { "id": "i1", "on": { "type": "sceneOpened" },
              "when": { "type": "all", "of": [ { "type": "hasItem", "item": "a" }, { "type": "weather" } ] } }
            """));

        Assert.Equal("rules.unknown-type", e.Code);
        Assert.Equal("$.interactions[0].when.of[1].type", e.Path);
        Assert.Contains("hasItem", e.Message);
    }

    [Fact]
    public void Unknown_property_is_rejected_so_typos_do_not_pass_silently()
    {
        var e = Fails(Wrap("""
            { "id": "i1", "on": { "type": "sceneOpened" }, "effects": [ { "type": "grantItem", "item": "a", "cuont": 2 } ] }
            """));

        Assert.Equal("rules.unknown-property", e.Code);
        Assert.Equal("$.interactions[0].effects[0].cuont", e.Path);
    }

    [Fact]
    public void Missing_required_property_is_reported()
    {
        var e = Fails(Wrap("""{ "id": "i1", "on": { "type": "itemUsed" } }"""));

        Assert.Equal("rules.missing-property", e.Code);
        Assert.Equal("$.interactions[0].on.item", e.Path);
    }

    [Fact]
    public void Duplicate_interaction_ids_are_rejected()
    {
        var e = Fails("""
            { "interactions": [
              { "id": "same", "on": { "type": "sceneOpened" } },
              { "id": "same", "on": { "type": "sceneOpened" } } ] }
            """);

        Assert.Equal("rules.duplicate-interaction", e.Code);
        Assert.Equal("$.interactions[1].id", e.Path);
    }

    [Theory]
    [InlineData("""{ "type": "state", "ref": { "scope": "hunt", "name": "x" }, "op": "approx", "value": 1 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "state", "ref": { "scope": "galaxy", "name": "x" }, "value": 1 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "state", "ref": { "scope": "item", "name": "x" }, "value": 1 }""", "rules.missing-property")]
    [InlineData("""{ "type": "state", "ref": { "scope": "hunt", "id": "h", "name": "x" }, "value": 1 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "state", "ref": { "scope": "hunt", "name": "a/b" }, "value": 1 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "state", "ref": { "scope": "hunt", "name": "x" } }""", "rules.missing-property")]
    [InlineData("""{ "type": "hasItem", "item": "a", "count": 0 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "hasItem", "item": "a", "by": "nobody" }""", "rules.invalid-value")]
    [InlineData("""{ "type": "hasItem", "item": "a", "by": { "character": "c", "scene": "s" } }""", "rules.invalid-value")]
    [InlineData("""{ "type": "dateWindow" }""", "rules.invalid-value")]
    [InlineData("""{ "type": "dateWindow", "notBefore": "tomorrow-ish" }""", "rules.invalid-value")]
    [InlineData("""{ "type": "dateWindow", "notBefore": "2026-12-25T00:00:00Z", "notAfter": "2026-12-24T00:00:00Z" }""", "rules.invalid-value")]
    [InlineData("""{ "type": "elapsed", "ref": { "scope": "hunt", "name": "x" }, "seconds": -1 }""", "rules.invalid-value")]
    [InlineData("""{ "type": "not" }""", "rules.missing-property")]
    [InlineData("""{ "type": "all", "of": "nope" }""", "rules.expected-array")]
    [InlineData("""[ ]""", "rules.expected-object")]
    public void Invalid_conditions_are_rejected_with_a_specific_code(string condition, string code)
    {
        var e = Assert.Throws<RuleParseException>(() => RuleParser.ParseCondition(condition));
        Assert.Equal(code, e.Code);
    }

    [Theory]
    [InlineData("""{ "type": "reveal", "kind": "hologram" }""")]
    [InlineData("""{ "type": "reveal", "kind": "qr", "seconds": 0 }""")]
    [InlineData("""{ "type": "changeState", "ref": { "scope": "hunt", "name": "x" }, "by": "one" }""")]
    [InlineData("""{ "type": "moveItem", "item": "a", "from": "currentCharacter" }""")]
    [InlineData("""{ "type": "moveCharacter" }""")]
    [InlineData("""{ "type": "teleport" }""")]
    public void Invalid_effects_are_rejected(string effect)
    {
        Assert.Throws<RuleParseException>(() => RuleParser.ParseRuleSet(Wrap($$"""{ "id": "i", "on": { "type": "sceneOpened" }, "effects": [ {{effect}} ] }""")));
    }

    [Fact]
    public void Itemused_target_needs_exactly_one_of_puzzle_or_scene()
    {
        var e = Fails(Wrap("""{ "id": "i", "on": { "type": "itemUsed", "item": "k", "on": { "puzzle": "p", "scene": "s" } } }"""));
        Assert.Equal("rules.invalid-value", e.Code);
    }

    [Fact]
    public void State_defaults_and_character_attributes_are_read()
    {
        var rules = RuleParser.ParseRuleSet("""
            { "characters": { "thief": { "role": "thief", "level": 2 } },
              "stateDefaults": [ { "ref": { "scope": "hunt", "name": "lives" }, "value": 3 },
                                 { "ref": { "scope": "character", "name": "hp" }, "value": 10 },
                                 { "ref": { "scope": "scene", "id": "hall", "name": "lit" }, "value": false } ] }
            """);

        Assert.Equal(3, rules.StateDefaults["hunt/lives"].GetInt32());
        Assert.Equal(10, rules.StateDefaults["character/*/hp"].GetInt32());
        Assert.False(rules.StateDefaults["scene/hall/lit"].GetBoolean());
        Assert.Equal("thief", rules.CharacterAttributes["thief"]["role"].GetString());
    }

    [Fact]
    public void Parsed_values_outlive_the_json_document()
    {
        // The parser must clone JsonElements: a disposed JsonDocument would make them throw on use.
        var rules = RuleParser.ParseRuleSet(Wrap("""
            { "id": "i", "on": { "type": "sceneOpened" },
              "when": { "type": "state", "ref": { "scope": "hunt", "name": "x" }, "value": { "a": [1, 2, 3] } } }
            """));

        var condition = Assert.IsType<StateCondition>(rules.Interactions[0].When);
        Assert.Equal("""{"a":[1,2,3]}""", condition.Value.GetRawText().Replace(" ", ""));
    }

    [Fact]
    public void Events_need_a_time_and_a_known_type()
    {
        using var ok = JsonDocument.Parse("""{ "type": "timeEvent", "now": "2026-12-24T10:00:00Z", "name": "noon" }""");
        Assert.Equal(new TimeEvent(DateTimeOffset.Parse("2026-12-24T10:00:00Z"), "noon"), RuleParser.ParseEvent(ok.RootElement));

        using var noTime = JsonDocument.Parse("""{ "type": "timeEvent", "name": "noon" }""");
        Assert.Equal("rules.missing-property", Assert.Throws<RuleParseException>(() => RuleParser.ParseEvent(noTime.RootElement)).Code);

        using var unknown = JsonDocument.Parse("""{ "type": "sneeze", "now": "2026-12-24T10:00:00Z" }""");
        Assert.Equal("rules.unknown-type", Assert.Throws<RuleParseException>(() => RuleParser.ParseEvent(unknown.RootElement)).Code);
    }
}

using System.Text.Json;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

public class HuntTests
{
    /// <summary>A hunt with two scenes and a card for each.</summary>
    private static (Hunt Hunt, Scene Hall, Scene Box) NewHunt()
    {
        var hunt = Hunt.Create(PlayFixtures.Owner, "Julejagt", null, null, T0);
        var hall = hunt.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);
        var box = hunt.AddScene("Kassen", null, SceneMedium.Virtual, null, T0);
        hunt.SyncEntryPoints(T0);
        return (hunt, hall, box);
    }

    [Fact]
    public void A_hunt_gets_one_entry_point_per_scene_with_unique_unguessable_tokens()
    {
        var (hunt, hall, box) = NewHunt();

        Assert.Equal(2, hunt.EntryPoints.Count);
        Assert.Equal(new[] { hall.Id, box.Id }.Order(), hunt.EntryPoints.Select(e => e.SceneId).Order());
        Assert.Equal(2, hunt.EntryPoints.Select(e => e.Token).Distinct().Count());
        Assert.All(hunt.EntryPoints, e => Assert.Matches("^[A-Za-z0-9_-]{22}$", e.Token)); // 128 random bits, URL-safe
        Assert.Equal(PlayFixtures.Owner, hunt.OwnerId);
    }

    [Fact]
    public void A_new_hunt_is_empty_and_needs_a_title_and_an_owner()
    {
        var hunt = Hunt.Create(PlayFixtures.Owner, "  Hjemme hos mormor ", null, null, T0);

        Assert.Equal("Hjemme hos mormor", hunt.Title);
        Assert.Empty(hunt.Scenes);
        Assert.Empty(hunt.EntryPoints);
        Assert.Equal("blueprint.title.required", Assert.Throws<DomainException>(() => Hunt.Create(PlayFixtures.Owner, "  ", null, null, T0)).Code);
        Assert.Equal("blueprint.owner.required", Assert.Throws<DomainException>(() => Hunt.Create(Guid.Empty, "x", null, null, T0)).Code);
    }

    [Fact]
    public void A_title_that_is_too_long_is_rejected()
    {
        var e = Assert.Throws<DomainException>(() => Hunt.Create(PlayFixtures.Owner, new string('x', Plan.MaxTitleLength + 1), null, null, T0));

        Assert.Equal("blueprint.title.too-long", e.Code);
        Assert.Equal(Plan.MaxTitleLength, e.Parameters["max"]);
    }

    [Fact]
    public void A_hunt_without_scenes_cannot_be_played()
    {
        var empty = Hunt.Create(PlayFixtures.Owner, "Tom", null, null, T0);

        Assert.Equal("hunt.empty", Assert.Throws<DomainException>(() => Session.Start(empty, "ABC234", T0)).Code);
    }

    [Fact]
    public void Syncing_adds_new_scenes_keeps_existing_tokens_and_drops_dead_ones()
    {
        var (hunt, hall, box) = NewHunt();
        var hallToken = hunt.EntryPoints.Single(e => e.SceneId == hall.Id).Token;
        var boxToken = hunt.EntryPoints.Single(e => e.SceneId == box.Id).Token;

        Assert.False(hunt.SyncEntryPoints(T0.AddMinutes(1))); // nothing changed

        var attic = hunt.AddScene("Loftet", null, SceneMedium.Virtual, null, T0);
        hunt.RemoveScene(box.Id, T0);
        Assert.True(hunt.SyncEntryPoints(T0.AddMinutes(2)));

        Assert.Equal(hallToken, hunt.EntryPoints.Single(e => e.SceneId == hall.Id).Token);
        Assert.Contains(hunt.EntryPoints, e => e.SceneId == attic.Id);
        Assert.Null(hunt.FindEntryPoint(boxToken)); // the card for a deleted scene stops working
        Assert.Equal(2, hunt.EntryPoints.Count);
        Assert.Equal(T0.AddMinutes(2), hunt.UpdatedAt);
    }

    [Fact]
    public void An_entry_point_is_found_by_its_token_only()
    {
        var (hunt, _, _) = NewHunt();
        var entry = hunt.EntryPoints[0];

        Assert.Same(entry, hunt.FindEntryPoint(entry.Token));
        Assert.Null(hunt.FindEntryPoint("nope"));
        Assert.Null(hunt.FindEntryPoint(entry.Token + "x"));
    }

    [Fact]
    public void Tokens_do_not_repeat()
    {
        var tokens = Enumerable.Range(0, 1000).Select(_ => EntryTokens.Generate()).ToList();

        Assert.Equal(1000, tokens.Distinct().Count());
    }

    [Fact]
    public void Every_entry_point_has_a_short_code_that_is_unique_in_the_hunt_and_never_changes()
    {
        var (hunt, _, _) = NewHunt();
        var codes = hunt.EntryPoints.ToDictionary(e => e.SceneId, e => e.Code);

        Assert.All(hunt.EntryPoints, e => Assert.Matches("^[A-HJKMNP-Z2-9]{8}$", e.Code)); // no 0, O, 1, I or L
        Assert.Equal(hunt.EntryPoints.Count, hunt.EntryPoints.Select(e => e.Code).Distinct().Count());

        hunt.AddScene("Loftet", null, SceneMedium.Virtual, null, T0);
        hunt.SyncEntryPoints(T0.AddMinutes(1));

        Assert.All(codes, c => Assert.Equal(c.Value, hunt.EntryPoints.Single(e => e.SceneId == c.Key).Code));
        Assert.Equal(3, hunt.EntryPoints.Select(e => e.Code).Distinct().Count());
    }

    [Theory]
    [InlineData("abcd-efgh", "ABCDEFGH")]
    [InlineData("  ab cd  EF-gh ", "ABCDEFGH")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void A_typed_code_is_normalised_and_printed_in_two_groups(string? typed, string expected)
    {
        Assert.Equal(expected, EntryCodes.Normalise(typed));
        Assert.Equal("ABCD-EFGH", EntryCodes.Format("ABCDEFGH"));
    }
}

public class TokenTests
{
    [Fact]
    public void Join_codes_have_six_characters_without_look_alikes()
    {
        for (var i = 0; i < 500; i++)
        {
            Assert.Matches("^[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{6}$", JoinCodes.Generate());
        }
    }

    [Theory]
    [InlineData("ab3k9x", "AB3K9X")]
    [InlineData(" ab3 k9x ", "AB3K9X")]
    [InlineData("AB3-K9X", "AB3K9X")]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void Join_codes_are_matched_ignoring_case_spaces_and_dashes(string? input, string expected) =>
        Assert.Equal(expected, JoinCodes.Normalise(input));

    [Fact]
    public void Device_tokens_are_random_and_only_their_hash_is_comparable()
    {
        var a = DeviceTokens.Generate();
        var b = DeviceTokens.Generate();

        Assert.NotEqual(a, b);
        Assert.True(a.Length >= 43);
        Assert.Equal(DeviceTokens.Hash(a), DeviceTokens.Hash(a));
        Assert.NotEqual(DeviceTokens.Hash(a), DeviceTokens.Hash(b));
        Assert.DoesNotContain(a, DeviceTokens.Hash(a));
    }
}

public class ContentValidationTests
{
    private static RuleParseException Rejected(Action act) => Assert.Throws<RuleParseException>(act);

    private static Blueprint BlueprintWithScene(out Scene scene)
    {
        var bp = Blueprint.Create(PlayFixtures.Owner, "X", null, null, T0);
        scene = bp.AddScene("S", null, SceneMedium.Virtual, null, T0);
        return bp;
    }

    // --- Blocks ---

    [Fact]
    public void Valid_blocks_round_trip_in_order()
    {
        var bp = BlueprintWithScene(out var scene);

        bp.SetSceneBlocks(scene.Id, J("""
            [ { "id": "a", "type": "text", "config": { "text": "Hi" } },
              { "id": "b", "type": "image", "config": { "image": { "kind": "url", "url": "https://example.test/x.png" }, "alt": "A box", "caption": "Look" } },
              { "id": "c", "type": "code-word", "config": { "answer": "bær" } } ]
            """), T0);

        Assert.Equal(["a", "b", "c"], scene.Blocks.Select(b => b.Id));
        Assert.Equal(["text", "image", "code-word"], scene.Blocks.Select(b => b.Type));
    }

    [Fact]
    public void Replacing_blocks_replaces_them_all()
    {
        var bp = BlueprintWithScene(out var scene);
        bp.SetSceneBlocks(scene.Id, J("""[ { "id": "a", "type": "text", "config": { "text": "Hi" } } ]"""), T0);

        bp.SetSceneBlocks(scene.Id, J("[]"), T0.AddMinutes(1));

        Assert.Empty(scene.Blocks);
        Assert.Equal(T0.AddMinutes(1), bp.UpdatedAt);
    }

    [Theory]
    [InlineData("""[ { "id": "a", "type": "hologram", "config": {} } ]""", "rules.unknown-type", "$[0].type")]
    [InlineData("""[ { "id": "a b", "type": "text", "config": { "text": "x" } } ]""", "rules.invalid-value", "$[0].id")]
    [InlineData("""[ { "id": "a/b", "type": "text", "config": { "text": "x" } } ]""", "rules.invalid-value", "$[0].id")]
    [InlineData("""[ { "type": "text", "config": { "text": "x" } } ]""", "rules.missing-property", "$[0].id")]
    [InlineData("""[ { "id": "a", "type": "text" } ]""", "rules.missing-property", "$[0].config")]
    [InlineData("""[ { "id": "a", "type": "text", "config": {} } ]""", "rules.missing-property", "$[0].config.text")]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x", "colour": "red" } } ]""", "rules.unknown-property", "$[0].config.colour")]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x", "style": "shouting" } } ]""", "rules.invalid-value", "$[0].config.style")]
    [InlineData("""[ { "id": "a", "type": "image", "config": { "image": { "kind": "url", "url": "javascript:alert(1)" }, "alt": "x" } } ]""", "rules.invalid-value", "$[0].config.image.url")]
    [InlineData("""[ { "id": "a", "type": "image", "config": { "image": { "kind": "url", "url": "//evil.test/x.png" }, "alt": "x" } } ]""", "rules.invalid-value", "$[0].config.image.url")]
    [InlineData("""[ { "id": "a", "type": "image", "config": { "image": { "kind": "url", "url": "https://x.test/a.png" } } } ]""", "rules.missing-property", "$[0].config.alt")]
    [InlineData("""[ { "id": "a", "type": "image", "config": { "alt": "x" } } ]""", "rules.missing-property", "$[0].config.image")]
    [InlineData("""[ { "id": "a", "type": "image", "config": { "image": { "kind": "teleport" }, "alt": "x" } } ]""", "rules.invalid-value", "$[0].config.image.kind")]
    [InlineData("""[ { "id": "a", "type": "code-word", "config": { "answer": 5 } } ]""", "rules.invalid-value", "$[0].config.answer")] // an empty answer is saved and reported as to do instead
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x" } }, { "id": "a", "type": "text", "config": { "text": "y" } } ]""", "rules.duplicate-id", "$[1].id")]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x" }, "visibleWhen": { "type": "weather" } } ]""", "rules.unknown-type", "$[0].visibleWhen.type")]
    [InlineData("""{ "id": "a" }""", "rules.expected-array", "$")]
    public void Invalid_blocks_are_rejected_with_a_code_and_the_path(string blocks, string code, string path)
    {
        var bp = BlueprintWithScene(out var scene);

        var e = Rejected(() => bp.SetSceneBlocks(scene.Id, J(blocks), T0));

        Assert.Equal(code, e.Code);
        Assert.Equal(path, e.Path);
        Assert.Empty(scene.Blocks); // a rejected document leaves the scene as it was
    }

    [Fact]
    public void Block_ids_are_unique_across_the_whole_blueprint()
    {
        var f = new PlayFixtures();

        var e = Rejected(() => f.Blueprint.SetSceneBlocks(
            f.Box.Id, J("""[ { "id": "gate", "type": "text", "config": { "text": "x" } } ]"""), T0));

        Assert.Equal("rules.duplicate-id", e.Code);
        Assert.Equal("$[0].id", e.Path);
    }

    [Fact]
    public void Replacing_a_scenes_own_block_with_the_same_id_is_fine()
    {
        var f = new PlayFixtures();

        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""[ { "id": "gate", "type": "text", "config": { "text": "now plain text" } } ]"""), T0);

        Assert.Equal("text", f.Hall.Blocks.Single().Type);
    }

    [Fact]
    public void Too_many_blocks_are_rejected()
    {
        var bp = BlueprintWithScene(out var scene);
        var blocks = string.Join(",", Enumerable.Range(0, BlockParser.MaxBlocksPerScene + 1).Select(i => $$"""{ "id": "b{{i}}", "type": "text", "config": { "text": "x" } }"""));

        Assert.Equal("rules.invalid-value", Rejected(() => bp.SetSceneBlocks(scene.Id, J($"[{blocks}]"), T0)).Code);
    }

    [Fact]
    public void Blocks_for_a_scene_that_is_not_in_the_blueprint_are_rejected()
    {
        var bp = BlueprintWithScene(out _);

        Assert.Equal("scene.not-found", Assert.Throws<DomainException>(() => bp.SetSceneBlocks(Guid.NewGuid(), J("[]"), T0)).Code);
    }

    // --- Characters ---

    [Fact]
    public void Characters_are_read_with_their_names_and_attributes()
    {
        var bp = BlueprintWithScene(out _);

        bp.SetCharacters(J("""[ { "id": "thief", "name": "  Tyven ", "attributes": { "role": "thief", "level": 2 } } ]"""), T0);

        var thief = Assert.Single(bp.Characters);
        Assert.Equal("Tyven", thief.Name);
        Assert.Equal("thief", thief.Attributes["role"].GetString());
        Assert.Equal(2, thief.Attributes["level"].GetInt32());
    }

    [Theory]
    [InlineData("""[ { "id": "a", "name": "A" }, { "id": "a", "name": "B" } ]""", "rules.duplicate-id")]
    [InlineData("""[ { "id": "a b", "name": "A" } ]""", "rules.invalid-value")]
    [InlineData("""[ { "id": "a" } ]""", "rules.missing-property")]
    [InlineData("""[ { "id": "a", "name": "A", "colour": "red" } ]""", "rules.unknown-property")]
    [InlineData("""{ "id": "a" }""", "rules.expected-array")]
    public void Invalid_characters_are_rejected(string characters, string code)
    {
        var bp = BlueprintWithScene(out _);

        Assert.Equal(code, Rejected(() => bp.SetCharacters(J(characters), T0)).Code);
        Assert.Empty(bp.Characters);
    }

    // --- Rules ---

    [Fact]
    public void Rules_are_validated_when_stored()
    {
        var bp = BlueprintWithScene(out _);

        var e = Rejected(() => bp.SetRules(J("""{ "interactions": [ { "id": "x", "on": { "type": "sneeze" } } ] }"""), T0));

        Assert.Equal("rules.unknown-type", e.Code);
        Assert.Equal("$.interactions[0].on.type", e.Path);
        Assert.Empty(bp.Rules.Interactions);
    }

    [Fact]
    public void Valid_rules_are_stored_and_read_back()
    {
        var f = new PlayFixtures();

        Assert.Equal(["solve", "enter-box", "psst", "use-key"], f.Blueprint.Rules.Interactions.Select(i => i.Id));
    }

    [Fact]
    public void Characters_cannot_be_defined_inside_the_rules()
    {
        var bp = BlueprintWithScene(out _);

        var e = Rejected(() => bp.SetRules(J("""{ "characters": { "thief": { "role": "thief" } } }"""), T0));

        Assert.Equal("rules.not-allowed", e.Code);
    }

    [Fact]
    public void A_new_blueprint_has_empty_content()
    {
        var bp = BlueprintWithScene(out var scene);

        Assert.Empty(scene.Blocks);
        Assert.Empty(bp.Characters);
        Assert.Empty(bp.Rules.Interactions);
    }
}

public class PuzzleTypeTests
{
    private static readonly JsonElement CodeWordConfig = J("""{ "answer": "Bær", "prompt": "Which?" }""");
    private static readonly IBlockType CodeWord = BlockTypes.Find("code-word")!;
    private static readonly BlockStatus Fresh = new(false, null);

    [Fact]
    public void The_registry_has_the_built_in_types()
    {
        Assert.Equal(
            [
                "backdrop", "box", "button", "character-picker", "chess-diagram", "cipher", "code-word", "colour-match", "columns", "current-character", "divider",
                "drag-match", "hint-card", "image", "inventory", "morse-lamp", "room-items", "sequence-memory", "text", "wire-cut",
            ],
            BlockTypes.Ids.Order());
        Assert.Null(BlockTypes.Find("nope"));
    }

    [Fact]
    public void Only_code_word_is_interactive()
    {
        Assert.False(BlockTypes.Find("text")!.Interactive);
        Assert.False(BlockTypes.Find("image")!.Interactive);
        Assert.True(CodeWord.Interactive);
    }

    [Theory]
    [InlineData("bær", AttemptStatus.Solved)]
    [InlineData("  BÆR  ", AttemptStatus.Solved)]
    [InlineData("baer", AttemptStatus.Wrong)] // ae is not the Danish letter
    [InlineData("bar", AttemptStatus.Wrong)]
    [InlineData("b ær", AttemptStatus.Wrong)]
    public void A_code_word_is_compared_ignoring_case_and_spacing_but_keeping_danish_letters(string typed, AttemptStatus expected) =>
        Assert.Equal(expected, CodeWord.Attempt(CodeWordConfig, Text(typed), Fresh).Status);

    [Fact]
    public void A_wrong_code_word_says_why_with_a_stable_code()
    {
        Assert.Equal("wrong", CodeWord.Attempt(CodeWordConfig, Text("x"), Fresh).Feedback);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[\"a\"]")]
    [InlineData("\"\"")]
    public void A_code_word_attempt_must_be_a_non_empty_string(string input)
    {
        var e = Assert.Throws<DomainException>(() => CodeWord.Attempt(CodeWordConfig, J(input), Fresh));

        Assert.Equal("play.attempt.invalid", e.Code);
    }

    [Fact]
    public void A_very_long_attempt_is_rejected()
    {
        Assert.Throws<DomainException>(() => CodeWord.Attempt(CodeWordConfig, Text(new string('x', 201)), Fresh));
    }

    [Fact]
    public void The_code_word_view_shows_the_prompt_and_never_the_answer()
    {
        var view = CodeWord.View(CodeWordConfig, Fresh).ToJsonString();

        Assert.Contains("Which?", view);
        Assert.DoesNotContain("Bær", view);
        Assert.DoesNotContain("answer", view);
    }

    [Fact]
    public void Display_types_cannot_be_attempted()
    {
        Assert.Equal(
            "play.puzzle.not-interactive",
            Assert.Throws<DomainException>(() => BlockTypes.Find("text")!.Attempt(J("""{ "text": "x" }"""), Text("x"), Fresh)).Code);
    }

    [Fact]
    public void The_text_view_defaults_to_the_body_style()
    {
        var view = BlockTypes.Find("text")!.View(J("""{ "text": "Hello" }"""), Fresh);

        Assert.Equal("Hello", (string?)view["text"]);
        Assert.Equal("body", (string?)view["style"]);
    }
}

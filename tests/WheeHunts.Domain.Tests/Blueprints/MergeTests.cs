using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// Merging one scene of a blueprint into a scene of a plan: the blocks and setup blocks go at the end, what the scene needs is
/// added with unique ids, and the rest of the target scene and of the source stays as it was.
/// </summary>
public class MergeTests
{
    private sealed record Source(Blueprint Blueprint, Scene Chart, Scene Elsewhere);

    /// <summary>
    /// A blueprint of two scenes. "Chart" is what gets merged: a code word <c>gate</c>, a text that shows once <c>open</c> holds,
    /// a handout and a setup note, an item, a role and two rules. "Elsewhere" holds a block <c>far</c> that one more rule is about.
    /// </summary>
    private static Source Blueprint2()
    {
        var blueprint = Blueprint.Create(Owner, "Kodeark", null, "da", T0);
        var chart = blueprint.AddScene("Chart", "Decoder", SceneMedium.Hybrid, null, T0);
        var elsewhere = blueprint.AddScene("Elsewhere", null, SceneMedium.Virtual, null, T0);
        blueprint.SetSceneBlocks(chart.Id, J("""
            [ { "id": "gate", "type": "code-word", "config": { "answer": "MORSE" } },
              { "id": "note", "type": "text", "config": { "text": "well done" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true } } ]
            """), T0);
        blueprint.SetSceneBlocks(elsewhere.Id, J("""[ { "id": "far", "type": "text", "config": { "text": "far away" } } ]"""), T0);
        blueprint.SetSceneSetupBlocks(chart.Id, J("""
            [ { "id": "s1", "section": "setup", "type": "text", "config": { "text": "Print the chart." } },
              { "id": "sheet", "section": "handout", "type": "text", "config": { "text": "A = .-   B = -..." } } ]
            """), T0);
        blueprint.SetCharacters(J($$"""[ { "id": "kid", "name": "Kid", "startScene": "{{chart.Id}}" } ]"""), T0);
        blueprint.SetItems(J($$"""[ { "id": "key", "name": "Key", "start": [ { "scene": "{{chart.Id}}", "count": 1 } ] } ]"""), T0);
        blueprint.SetRules(J("""
            { "stateDefaults": [ { "ref": { "scope": "hunt", "name": "open" }, "value": false } ],
              "interactions": [
                { "id": "open-gate", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                  "effects": [ { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": true } ] },
                { "id": "far-reward", "on": { "type": "puzzleSolved", "puzzle": "far" },
                  "effects": [ { "type": "grantItem", "item": "key" } ] } ] }
            """), T0);
        return new Source(blueprint, chart, elsewhere);
    }

    /// <summary>
    /// A hunt with the scene to merge into ("Target", one text block <c>own</c> and a setup note <c>s1</c>) and another scene that
    /// already has a block called <c>gate</c>.
    /// </summary>
    private static (Hunt Hunt, Scene Target, Scene Other) Target()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var target = hunt.AddScene("Target", "Where it goes", SceneMedium.Physical, "The hall", T0);
        var other = hunt.AddScene("Other", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(target.Id, J("""[ { "id": "own", "type": "text", "config": { "text": "mine" } } ]"""), T0);
        hunt.SetSceneBlocks(other.Id, J("""[ { "id": "gate", "type": "code-word", "config": { "answer": "OTHER" } } ]"""), T0);
        hunt.SetSceneSetupBlocks(target.Id, J("""[ { "id": "s1", "section": "setup", "type": "text", "config": { "text": "Mine." } } ]"""), T0);
        return (hunt, target, other);
    }

    private static string[] BlockIds(Scene scene) => scene.Blocks.Select(b => b.Id).ToArray();

    [Fact]
    public void Blocks_and_setup_blocks_are_added_at_the_end_in_their_own_order()
    {
        var s = Blueprint2();
        var (hunt, target, other) = Target();

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        // "gate" is already used in another scene, so the copy is renamed.
        Assert.Equal(["own", "gate-2", "note"], BlockIds(target));
        Assert.Equal(["s1", "s1-2", "sheet"], target.SetupBlocks.Select(b => b.Id));
        Assert.Equal(["setup", "setup", "handout"], target.SetupBlocks.Select(b => b.Section));
        Assert.Equal(["gate"], BlockIds(other));
    }

    [Fact]
    public void The_target_scene_keeps_its_own_title_description_place_and_medium()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.Equal(("Target", "Where it goes", "The hall", SceneMedium.Physical), (target.Title, target.Description, target.Place, target.Medium));
        Assert.Equal(2, hunt.Scenes.Count); // no scene is added, and nothing is connected
        Assert.Empty(hunt.Connections);
    }

    [Fact]
    public void Everything_that_mentions_a_renamed_block_follows_the_rename()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.Contains("\"puzzle\":\"gate-2\"", hunt.RulesJson.Replace(" ", ""));
        Assert.DoesNotContain("\"puzzle\":\"gate\"", hunt.RulesJson.Replace(" ", ""));
        Assert.Equal(["open-gate"], hunt.Rules.Interactions.Select(i => i.Id));
    }

    [Fact]
    public void Items_roles_and_state_it_needs_come_along_and_point_at_the_target_scene()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.Equal(["key"], hunt.Items.Select(i => i.Id));
        Assert.Equal(target.Id.ToString(), Assert.Single(hunt.Items[0].Start).SceneId);
        Assert.Equal(target.Id.ToString(), Assert.Single(hunt.Characters).StartScene);
        Assert.Contains("open", hunt.RulesJson);
    }

    [Fact]
    public void A_rule_about_another_scene_of_the_source_is_left_out_and_reported()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();

        var merged = hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.DoesNotContain(hunt.Rules.Interactions, i => i.Id == "far-reward");
        Assert.Contains(new LeftOut("rule", "far-reward", "outside"), merged.LeftOut);
    }

    [Fact]
    public void Merging_the_same_scene_twice_gives_two_independent_copies()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);
        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.Equal(["own", "gate-2", "note", "gate-3", "note-2"], BlockIds(target));
        Assert.Equal(["open-gate", "open-gate-2"], hunt.Rules.Interactions.Select(i => i.Id));
        Assert.Equal(["key", "key-2"], hunt.Items.Select(i => i.Id));
        Assert.Equal(["s1", "s1-2", "sheet", "s1-3", "sheet-2"], target.SetupBlocks.Select(b => b.Id));
    }

    [Fact]
    public void The_source_is_not_changed()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();
        var before = (s.Chart.BlocksJson, s.Chart.SetupBlocksJson, s.Blueprint.RulesJson, s.Blueprint.ItemsJson, s.Blueprint.UpdatedAt);

        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0.AddHours(1));

        Assert.Equal(before, (s.Chart.BlocksJson, s.Chart.SetupBlocksJson, s.Blueprint.RulesJson, s.Blueprint.ItemsJson, s.Blueprint.UpdatedAt));
    }

    [Fact]
    public void A_blueprint_can_be_merged_into_another_blueprint()
    {
        var s = Blueprint2();
        var target = Blueprint.Create(Owner, "Dele", null, "da", T0);
        var scene = target.AddScene("Mine", null, SceneMedium.Virtual, null, T0);

        target.MergeIntoScene(scene.Id, s.Blueprint, s.Chart.Id, T0);

        Assert.Equal(["gate", "note"], BlockIds(scene));
        Assert.Equal(["key"], target.Items.Select(i => i.Id));
    }

    [Fact]
    public void A_scene_that_is_not_in_the_source_is_refused_and_nothing_changes()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();
        var before = (target.BlocksJson, target.SetupBlocksJson, hunt.RulesJson, hunt.ItemsJson, hunt.CharactersJson);

        var e = Assert.Throws<DomainException>(() => hunt.MergeIntoScene(target.Id, s.Blueprint, Guid.NewGuid(), T0));

        Assert.Equal("scene.not-found", e.Code);
        Assert.Equal(before, (target.BlocksJson, target.SetupBlocksJson, hunt.RulesJson, hunt.ItemsJson, hunt.CharactersJson));
    }

    [Fact]
    public void A_target_scene_that_is_not_in_the_plan_is_refused()
    {
        var s = Blueprint2();
        var (hunt, _, _) = Target();

        var e = Assert.Throws<DomainException>(() => hunt.MergeIntoScene(Guid.NewGuid(), s.Blueprint, s.Chart.Id, T0));

        Assert.Equal("scene.not-found", e.Code);
    }

    [Fact]
    public void A_merge_that_does_not_fit_leaves_the_plan_untouched()
    {
        // The source scene has the most setup blocks a scene may hold; the target already has one, so the sum is too many.
        var source = Blueprint.Create(Owner, "Stort", null, null, T0);
        var big = source.AddScene("Big", null, SceneMedium.Virtual, null, T0);
        var setup = string.Join(",", Enumerable.Range(0, SetupBlockParser.MaxBlocksPerScene)
            .Select(i => $$"""{ "id": "b{{i}}", "section": "setup", "type": "text", "config": { "text": "x" } }"""));
        source.SetSceneSetupBlocks(big.Id, J($"[{setup}]"), T0);
        source.SetItems(J("""[ { "id": "thing", "name": "Thing" } ]"""), T0);
        var (hunt, target, _) = Target();
        var before = (target.BlocksJson, target.SetupBlocksJson, hunt.ItemsJson, hunt.UpdatedAt);

        Assert.Throws<RuleParseException>(() => hunt.MergeIntoScene(target.Id, source, big.Id, T0.AddHours(1)));

        Assert.Equal(before, (target.BlocksJson, target.SetupBlocksJson, hunt.ItemsJson, hunt.UpdatedAt));
    }

    [Fact]
    public void A_handout_is_a_setup_section_and_an_unknown_section_is_still_refused()
    {
        var (hunt, target, _) = Target();

        hunt.SetSceneSetupBlocks(target.Id, J("""[ { "id": "h", "section": "handout", "type": "text", "config": { "text": "Sheet" } } ]"""), T0);
        var e = Assert.Throws<RuleParseException>(() =>
            hunt.SetSceneSetupBlocks(target.Id, J("""[ { "id": "h", "section": "poster", "type": "text", "config": { "text": "Sheet" } } ]"""), T0));

        Assert.Equal("handout", Assert.Single(target.SetupBlocks).Section);
        Assert.Contains("handout", e.Message);
    }

    [Fact]
    public void A_handout_is_never_part_of_what_a_game_is_played_from()
    {
        var s = Blueprint2();
        var (hunt, target, _) = Target();
        hunt.MergeIntoScene(target.Id, s.Blueprint, s.Chart.Id, T0);

        var snapshot = WheeHunts.Domain.Play.PlayContent.Snapshot(hunt);

        Assert.Contains(target.SetupBlocks, b => b.Section == SetupSections.Handout);
        Assert.DoesNotContain("A = .-", snapshot);
        Assert.DoesNotContain("Print the chart", snapshot);
        Assert.DoesNotContain("handout", snapshot);
    }

    [Fact]
    public void Handouts_survive_adding_a_blueprint_and_lifting_scenes()
    {
        var s = Blueprint2();
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);

        hunt.AddFragment(s.Blueprint, T0);
        var lifted = PlanFragments.Select(hunt, [hunt.Scenes[0].Id]).ToBlueprint("Igen", null, new HashSet<Guid>(), T0).Blueprint;

        Assert.Contains(hunt.Scenes[0].SetupBlocks, b => b.Section == SetupSections.Handout);
        Assert.Contains(lifted.Scenes[0].SetupBlocks, b => b.Section == SetupSections.Handout);
    }
}

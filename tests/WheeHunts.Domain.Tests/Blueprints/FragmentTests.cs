using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// Lifting scenes out of a hunt into a blueprint, and adding a blueprint to a hunt. Both copy, give every copied id a
/// place in its new plan, and leave the source alone.
/// </summary>
public class FragmentTests
{
    private static readonly Guid PublicImage = Guid.Parse("0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b");
    private static readonly Guid PrivateImage = Guid.Parse("0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c");

    private sealed record Source(Hunt Hunt, Scene A, Scene B, Scene C);

    /// <summary>
    /// Scenes A -> B -> C. A and B are what gets lifted in most tests; C is the rest of the hunt. A holds a gate and a note that
    /// only shows once the hunt-level state "open" is true; B holds a chest; C holds something far away.
    /// </summary>
    private static Source Hunt3()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var a = hunt.AddScene("A", "In the hall", SceneMedium.Virtual, "Mormors gang", T0);
        var b = hunt.AddScene("B", null, SceneMedium.Hybrid, null, T0);
        var c = hunt.AddScene("C", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(a.Id, J($$"""
            [ { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } },
              { "id": "note", "type": "text", "config": { "text": "key key gate" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true } },
              { "id": "photo", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{PrivateImage}}" }, "alt": "x" } },
              { "id": "logo", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{PublicImage}}" }, "alt": "y" } } ]
            """), T0);
        hunt.SetSceneBlocks(b.Id, J("""[ { "id": "chest", "type": "code-word", "config": { "answer": "GULD" } } ]"""), T0);
        hunt.SetSceneBlocks(c.Id, J("""[ { "id": "far", "type": "text", "config": { "text": "far away" } } ]"""), T0);
        hunt.SetSceneSetupBlocks(a.Id, J($$"""[ { "id": "s1", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{PrivateImage}}" }, "alt": "where" } } ]"""), T0);
        hunt.Connect(a.Id, b.Id, false, T0);
        hunt.Connect(b.Id, c.Id, true, T0);
        hunt.SetCharacters(J($$"""[ { "id": "mum", "name": "Mum" }, { "id": "kid", "name": "Kid", "startScene": "{{a.Id}}" } ]"""), T0);
        hunt.SetItems(J($$"""
            [ { "id": "key", "name": "Key", "icon": { "kind": "asset", "mediaId": "{{PrivateImage}}" },
                "start": [ { "scene": "{{a.Id}}", "count": 1 }, { "scene": "{{c.Id}}" }, { "character": "mum" } ] },
              { "id": "coin", "name": "Coin" } ]
            """), T0);
        hunt.SetRules(J($$"""
            { "stateDefaults": [ { "ref": { "scope": "hunt", "name": "open" }, "value": false },
                                 { "ref": { "scope": "scene", "id": "{{c.Id}}", "name": "visited" }, "value": 0 } ],
              "interactions": [
                { "id": "open-gate", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                  "effects": [ { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": true },
                               { "type": "createItem", "item": "key", "at": { "scene": "{{a.Id}}" } } ] },
                { "id": "open-chest", "on": { "type": "puzzleSolved", "puzzle": "chest" },
                  "when": { "type": "hasItem", "item": "key" },
                  "effects": [ { "type": "grantItem", "item": "key", "character": "mum" } ] },
                { "id": "far-reward", "on": { "type": "puzzleSolved", "puzzle": "far" },
                  "effects": [ { "type": "grantItem", "item": "coin" } ] },
                { "id": "everywhere", "on": { "type": "sceneOpened" },
                  "effects": [ { "type": "reveal", "kind": "text", "content": "hi" } ] },
                { "id": "mixed", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                  "when": { "type": "characterAt", "character": "mum", "scene": "{{c.Id}}" },
                  "effects": [ { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": false } ] }
              ] }
            """), T0);
        return new Source(hunt, a, b, c);
    }

    private static readonly IReadOnlySet<Guid> OnlyPublic = new HashSet<Guid> { PublicImage };

    private static LiftResult Lift(Source s, params Scene[] scenes) =>
        PlanFragments.Select(s.Hunt, scenes.Select(x => x.Id).ToList()).ToBlueprint("Dele", null, OnlyPublic, T0);

    private static Hunt Empty() => Hunt.Create(Owner, "Ny", null, "da", T0);

    private static string[] Interactions(Plan p) => p.Rules.Interactions.Select(i => i.Id).ToArray();

    // =========================== Lift ===========================

    [Fact]
    public void Lifting_copies_the_scenes_and_only_the_connections_between_them_under_new_ids()
    {
        var s = Hunt3();

        var blueprint = Lift(s, s.A, s.B).Blueprint;

        Assert.Equal(["A", "B"], blueprint.Scenes.Select(x => x.Title));
        Assert.Empty(blueprint.Scenes.Select(x => x.Id).Intersect(s.Hunt.Scenes.Select(x => x.Id))); // ids must not repeat in the table
        var connection = Assert.Single(blueprint.Connections);
        Assert.Equal((blueprint.Scenes[0].Id, blueprint.Scenes[1].Id), (connection.FromSceneId, connection.ToSceneId));
        Assert.Equal(blueprint.Scenes[0].Id, blueprint.StartSceneId);
        Assert.Equal("da", blueprint.Language);
        Assert.Equal(Owner, blueprint.OwnerId);
        Assert.Equal(("In the hall", SceneMedium.Virtual), (blueprint.Scenes[0].Description, blueprint.Scenes[0].Medium));
        Assert.Equal(SceneMedium.Hybrid, blueprint.Scenes[1].Medium);
    }

    [Fact]
    public void Lifting_leaves_out_the_place_of_a_scene_because_it_names_a_room_in_someones_home()
    {
        var s = Hunt3();

        Assert.Null(Lift(s, s.A).Blueprint.Scenes[0].Place);
        Assert.Equal("Mormors gang", s.A.Place); // the hunt keeps it
    }

    [Fact]
    public void Lifting_changes_nothing_in_the_source()
    {
        var s = Hunt3();
        var before = (s.Hunt.RulesJson, s.Hunt.ItemsJson, s.Hunt.CharactersJson, s.Hunt.Scenes.Count, s.A.BlocksJson, s.Hunt.UpdatedAt);

        Lift(s, s.A, s.B);

        Assert.Equal(before, (s.Hunt.RulesJson, s.Hunt.ItemsJson, s.Hunt.CharactersJson, s.Hunt.Scenes.Count, s.A.BlocksJson, s.Hunt.UpdatedAt));
    }

    [Fact]
    public void Only_interactions_about_the_lifted_scenes_and_nothing_else_come_along_and_the_rest_is_reported()
    {
        var s = Hunt3();

        var result = Lift(s, s.A, s.B);

        Assert.Equal(["open-gate", "open-chest"], Interactions(result.Blueprint));
        Assert.Equivalent(
            new[] { new LeftOut("rule", "far-reward", "outside"), new LeftOut("rule", "everywhere", "unattached"), new LeftOut("rule", "mixed", "outside") },
            result.LeftOut.Where(l => l.Kind == "rule"));
    }

    [Fact]
    public void Items_that_start_in_the_lifted_scenes_or_are_used_by_their_rules_come_along_with_the_places_that_were_lifted()
    {
        var s = Hunt3();

        var blueprint = Lift(s, s.A, s.B).Blueprint;

        var key = Assert.Single(blueprint.Items); // "coin" is used only by a rule that stayed behind
        Assert.Equal("key", key.Id);
        Assert.Equal(2, key.Start.Count); // the floor of C stayed behind; the mum place and the floor of A came
        Assert.Contains(key.Start, p => p.CharacterId == "mum");
        Assert.Contains(key.Start, p => p.SceneId == blueprint.Scenes[0].Id.ToString());
        Assert.DoesNotContain(key.Start, p => p.SceneId == s.C.Id.ToString());
    }

    [Fact]
    public void Roles_come_along_when_they_start_in_a_lifted_scene_or_a_lifted_rule_uses_them()
    {
        var s = Hunt3();

        var blueprint = Lift(s, s.A, s.B).Blueprint;

        Assert.Equal(["mum", "kid"], blueprint.Characters.Select(c => c.Id)); // mum is used by open-chest, kid starts in A
        Assert.Equal(blueprint.Scenes[0].Id.ToString(), blueprint.Characters.Single(c => c.Id == "kid").StartScene);
    }

    [Fact]
    public void A_role_used_by_a_lifted_rule_but_starting_outside_starts_nowhere_in_the_blueprint()
    {
        var s = Hunt3();
        s.Hunt.SetCharacters(J($$"""[ { "id": "mum", "name": "Mum", "startScene": "{{s.C.Id}}" } ]"""), T0);

        var blueprint = Lift(s, s.A, s.B).Blueprint;

        Assert.Null(Assert.Single(blueprint.Characters).StartScene);
    }

    [Fact]
    public void State_defaults_come_along_when_what_they_belong_to_does()
    {
        var s = Hunt3();

        var lifted = Lift(s, s.A, s.B).Blueprint.Rules.StateDefaults.Keys;
        Assert.Equal(["hunt/open"], lifted); // the default for scene C stayed behind

        var all = Lift(s, s.A, s.B, s.C).Blueprint.Rules.StateDefaults.Keys.Order();
        Assert.Equal(2, all.Count());
    }

    [Fact]
    public void A_block_that_waits_for_something_outside_is_kept_and_reported_so_it_is_not_shown_early()
    {
        var s = Hunt3();
        s.Hunt.SetSceneBlocks(s.B.Id, J($$"""
            [ { "id": "chest", "type": "code-word", "config": { "answer": "GULD" } },
              { "id": "late", "type": "text", "config": { "text": "later" },
                "visibleWhen": { "type": "state", "ref": { "scope": "puzzle", "id": "far", "name": "solved" }, "value": true } } ]
            """), T0);

        var result = Lift(s, s.A, s.B);

        Assert.Contains(new LeftOut("condition", "late", "outside"), result.LeftOut);
        Assert.Contains(result.Blueprint.Scenes[1].Blocks, b => b.Id == "late" && b.VisibleWhen is not null);
    }

    [Fact]
    public void Private_images_are_cleared_everywhere_and_public_ones_stay()
    {
        var s = Hunt3();

        var blueprint = Lift(s, s.A, s.B).Blueprint;

        var blocks = blueprint.Scenes[0].Blocks;
        Assert.Equal("none", blocks.Single(b => b.Id == "photo").Config.GetProperty("image").GetProperty("kind").GetString());
        Assert.Equal("asset", blocks.Single(b => b.Id == "logo").Config.GetProperty("image").GetProperty("kind").GetString());
        Assert.DoesNotContain(PrivateImage.ToString(), blueprint.Scenes[0].SetupBlocksJson); // parent-only content too
        Assert.DoesNotContain(PrivateImage.ToString(), blueprint.ItemsJson); // the item icon
        Assert.Contains(PublicImage.ToString(), blueprint.Scenes[0].BlocksJson);
        Assert.Contains(PrivateImage.ToString(), s.A.BlocksJson); // the hunt keeps its photo
    }

    [Fact]
    public void A_sprite_whose_sheet_is_private_is_cleared_too()
    {
        var s = Hunt3();
        s.Hunt.SetSceneBlocks(s.B.Id, J($$"""
            [ { "id": "sprite", "type": "image", "config": { "image": { "kind": "sprite", "sheet": { "kind": "asset", "mediaId": "{{PrivateImage}}" }, "columns": 2, "rows": 2, "index": 1 }, "alt": "x" } } ]
            """), T0);

        var blueprint = Lift(s, s.B).Blueprint;

        Assert.Equal("none", blueprint.Scenes[0].Blocks[0].Config.GetProperty("image").GetProperty("kind").GetString());
    }

    [Fact]
    public void The_host_can_ask_which_images_a_selection_uses_before_deciding_which_are_public()
    {
        var s = Hunt3();

        var used = PlanFragments.Select(s.Hunt, [s.A.Id]).MediaIds;

        Assert.Equivalent(new[] { PublicImage, PrivateImage }, used);
        // C has no images of its own, but the key starts on its floor and comes along with its (private) icon.
        Assert.Equivalent(new[] { PrivateImage }, PlanFragments.Select(s.Hunt, [s.C.Id]).MediaIds);
        s.Hunt.SetItems(J("""[ { "id": "key", "name": "Key" } ]"""), T0);
        Assert.Empty(PlanFragments.Select(s.Hunt, [s.C.Id]).MediaIds); // nothing left that uses an image
    }

    [Fact]
    public void A_lifted_blueprint_may_have_empty_fields_and_never_complains()
    {
        var s = Hunt3();

        var blueprint = Lift(s, s.A).Blueprint; // the photo is cleared, so "photo" is an empty image now

        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Fact]
    public void Nothing_to_lift_and_scenes_that_are_not_in_the_plan_are_refused()
    {
        var s = Hunt3();

        Assert.Equal("lift.empty", Assert.Throws<DomainException>(() => PlanFragments.Select(s.Hunt, [])).Code);
        Assert.Equal("scene.not-found", Assert.Throws<DomainException>(() => PlanFragments.Select(s.Hunt, [Guid.NewGuid()])).Code);
    }

    // =========================== Add ===========================

    [Fact]
    public void Adding_copies_scenes_under_new_ids_leaves_them_unconnected_and_makes_the_first_one_the_start_when_there_is_none()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        var hunt = Empty();

        var added = hunt.AddFragment(blueprint, T0.AddMinutes(1));

        Assert.Equal(["A", "B"], hunt.Scenes.Select(x => x.Title));
        Assert.Empty(hunt.Scenes.Select(x => x.Id).Intersect(blueprint.Scenes.Select(x => x.Id)));
        Assert.Equal(hunt.Scenes[0].Id, hunt.StartSceneId);
        Assert.Single(hunt.Connections); // the one inside the fragment, nothing to the rest of the hunt
        Assert.Equal(blueprint.Scenes.Select(x => x.Id).Order(), added.Scenes.Keys.Order());
        Assert.Equal(hunt.Scenes.Select(x => x.Id).Order(), added.Scenes.Values.Order());
        Assert.Equal(T0.AddMinutes(1), hunt.UpdatedAt);
    }

    [Fact]
    public void Adding_to_a_hunt_that_has_a_start_scene_keeps_it()
    {
        var s = Hunt3();
        var hunt = Empty();
        var mine = hunt.AddScene("Min start", null, SceneMedium.Virtual, null, T0);

        hunt.AddFragment(Lift(s, s.A, s.B).Blueprint, T0);

        Assert.Equal(mine.Id, hunt.StartSceneId);
        Assert.Equal(3, hunt.Scenes.Count);
        Assert.Single(hunt.Connections); // inside the fragment only; nothing leads from "Min start"
        Assert.DoesNotContain(hunt.Connections, c => c.FromSceneId == mine.Id || c.ToSceneId == mine.Id);
    }

    [Fact]
    public void The_same_blueprint_can_be_added_twice_and_the_two_copies_do_not_share_anything()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        var hunt = Empty();

        hunt.AddFragment(blueprint, T0);
        hunt.AddFragment(blueprint, T0);

        // Block ids stay unique across the hunt: the second copy got a suffix.
        var blockIds = hunt.Scenes.SelectMany(x => x.Blocks.Flatten()).Select(b => b.Id).ToList();
        Assert.Equal(blockIds.Count, blockIds.Distinct().Count());
        Assert.Contains("gate", blockIds);
        Assert.Contains("gate-2", blockIds);

        // So do items, roles, rules and hunt state.
        Assert.Equal(["key", "key-2"], hunt.Items.Select(i => i.Id));
        Assert.Equal(["mum", "kid", "mum-2", "kid-2"], hunt.Characters.Select(c => c.Id));
        Assert.Equal(["open-gate", "open-chest", "open-gate-2", "open-chest-2"], Interactions(hunt));
        Assert.Equal(["hunt/open", "hunt/open-2"], hunt.Rules.StateDefaults.Keys.Order());
    }

    [Fact]
    public void Ids_inside_rules_and_conditions_are_rewritten_to_follow_what_they_point_at()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        var hunt = Empty();
        hunt.AddFragment(blueprint, T0);
        var second = hunt.AddFragment(blueprint, T0);
        var secondA = hunt.Scenes.Single(x => x.Id == second.Scenes[blueprint.Scenes[0].Id]);

        var openGate2 = hunt.Rules.Interactions.Single(i => i.Id == "open-gate-2");
        Assert.Equal("gate-2", ((PuzzleSolvedTrigger)openGate2.On).Puzzle);
        var setState = (SetStateEffect)openGate2.Effects[0];
        Assert.Equal("open-2", setState.Ref.Name);
        var createItem = (CreateItemEffect)openGate2.Effects[1];
        Assert.Equal("key-2", createItem.Item);
        Assert.Equal(secondA.Id.ToString(), createItem.At.Id); // the scene it points at is the new one

        var openChest2 = hunt.Rules.Interactions.Single(i => i.Id == "open-chest-2");
        Assert.Equal("key-2", ((HasItemCondition)openChest2.When!).Item);
        Assert.Equal("mum-2", ((GrantItemEffect)openChest2.Effects[0]).Character);

        // The note waits for the hunt state of its own copy.
        var note = secondA.Blocks.Single(b => b.Id == "note-2");
        Assert.Equal("open-2", ((StateCondition)note.VisibleWhen!).Ref.Name);

        // Roles that start in a scene, and where items start, follow the scene.
        Assert.Equal(secondA.Id.ToString(), hunt.Characters.Single(c => c.Id == "kid-2").StartScene);
        Assert.Contains(hunt.Items.Single(i => i.Id == "key-2").Start, p => p.SceneId == secondA.Id.ToString());
        Assert.Contains(hunt.Items.Single(i => i.Id == "key-2").Start, p => p.CharacterId == "mum-2");
    }

    [Fact]
    public void Text_that_only_looks_like_an_id_is_not_rewritten()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        var hunt = Empty();
        hunt.AddFragment(blueprint, T0);
        hunt.AddFragment(blueprint, T0);

        var note = hunt.Scenes.SelectMany(x => x.Blocks).Single(b => b.Id == "note-2");

        Assert.Equal("key key gate", note.Config.GetProperty("text").GetString());
    }

    [Fact]
    public void A_suffix_never_collides_with_an_id_that_is_already_taken()
    {
        var hunt = Empty();
        var scene = hunt.AddScene("S", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(scene.Id, J("""
            [ { "id": "gate", "type": "text", "config": { "text": "1" } }, { "id": "gate-2", "type": "text", "config": { "text": "2" } } ]
            """), T0);
        var blueprint = Blueprint.Create(Owner, "B", null, null, T0);
        var bs = blueprint.AddScene("S", null, SceneMedium.Virtual, null, T0);
        blueprint.SetSceneBlocks(bs.Id, J("""[ { "id": "gate", "type": "text", "config": { "text": "3" } } ]"""), T0);

        hunt.AddFragment(blueprint, T0);

        Assert.Equal(["gate", "gate-2", "gate-3"], hunt.Scenes.SelectMany(x => x.Blocks).Select(b => b.Id));
    }

    [Fact]
    public void The_default_role_team_is_never_renamed()
    {
        var blueprint = Blueprint.Create(Owner, "B", null, null, T0);
        blueprint.AddScene("S", null, SceneMedium.Virtual, null, T0);
        blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "start": [ { "character": "team" } ] } ]"""), T0);
        var hunt = Empty();
        hunt.AddScene("Mine", null, SceneMedium.Virtual, null, T0);

        hunt.AddFragment(blueprint, T0);

        Assert.Equal("team", Assert.Single(Assert.Single(hunt.Items).Start).CharacterId);
    }

    [Fact]
    public void A_fragment_that_does_not_fit_is_refused_and_the_hunt_is_left_as_it_was()
    {
        var hunt = Empty();
        var scene = hunt.AddScene("S", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(scene.Id, J("""[ { "id": "a", "type": "text", "config": { "text": "x" } } ]"""), T0);
        hunt.SetCharacters(J(string.Concat("[", string.Join(",", Enumerable.Range(0, 12).Select(i => $$"""{ "id": "r{{i}}", "name": "R" }""")), "]")), T0);
        var blueprint = Blueprint.Create(Owner, "B", null, null, T0);
        var bs = blueprint.AddScene("T", null, SceneMedium.Virtual, null, T0);
        blueprint.SetSceneBlocks(bs.Id, J("""[ { "id": "b", "type": "text", "config": { "text": "y" } } ]"""), T0);
        blueprint.SetCharacters(J(string.Concat("[", string.Join(",", Enumerable.Range(0, 12).Select(i => $$"""{ "id": "q{{i}}", "name": "Q" }""")), "]")), T0);
        var before = (hunt.Scenes.Count, hunt.Connections.Count, hunt.CharactersJson, hunt.ItemsJson, hunt.RulesJson, hunt.StartSceneId, hunt.Lineage, hunt.UpdatedAt);

        Assert.Throws<RuleParseException>(() => hunt.AddFragment(blueprint, T0.AddMinutes(5))); // 24 roles is more than 20

        Assert.Equal(before, (hunt.Scenes.Count, hunt.Connections.Count, hunt.CharactersJson, hunt.ItemsJson, hunt.RulesJson, hunt.StartSceneId, hunt.Lineage, hunt.UpdatedAt));
    }

    [Fact]
    public void A_blueprint_without_scenes_cannot_be_added()
    {
        var empty = Blueprint.Create(Owner, "Tom", null, null, T0);

        Assert.Equal("fragment.empty", Assert.Throws<DomainException>(() => Empty().AddFragment(empty, T0)).Code);
    }

    [Fact]
    public void A_hunt_that_starts_from_a_blueprint_remembers_it_and_one_that_already_has_content_does_not()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A).Blueprint;

        var fresh = Empty();
        fresh.AddFragment(blueprint, T0);
        Assert.Equal(new Lineage(blueprint.Id, Owner, null), fresh.Lineage);

        var started = Empty();
        started.AddScene("Mine", null, SceneMedium.Virtual, null, T0);
        started.AddFragment(blueprint, T0);
        Assert.Null(started.Lineage);
    }

    [Fact]
    public void The_entry_and_exit_scenes_of_a_blueprint_are_reported_where_they_ended_up()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        blueprint.SetEntryAndExit(blueprint.Scenes[0].Id, blueprint.Scenes[1].Id, T0);
        var hunt = Empty();
        hunt.AddScene("Mine", null, SceneMedium.Virtual, null, T0);

        var added = hunt.AddFragment(blueprint, T0);

        Assert.Equal(added.Scenes[blueprint.Scenes[0].Id], added.EntrySceneId);
        Assert.Equal(added.Scenes[blueprint.Scenes[1].Id], added.ExitSceneId);
        Assert.Contains(hunt.Scenes, x => x.Id == added.EntrySceneId);
        Assert.Equal("scene.not-found", Assert.Throws<DomainException>(() => blueprint.SetEntryAndExit(Guid.NewGuid(), null, T0)).Code);
    }

    [Fact]
    public void A_plan_may_be_added_to_another_whatever_it_is_so_recipes_can_be_blueprints_later()
    {
        var s = Hunt3();
        var other = Empty();

        other.AddFragment(s.Hunt, T0); // a hunt as the fragment

        Assert.Equal(3, other.Scenes.Count);
        Assert.Equal(2, other.Connections.Count);
        Assert.Null(other.Lineage); // only a blueprint can be a lineage
    }

    [Fact]
    public void Starting_items_that_no_longer_fit_the_roles_of_the_hunt_are_dropped()
    {
        var blueprint = Blueprint.Create(Owner, "B", null, null, T0);
        blueprint.AddScene("S", null, SceneMedium.Virtual, null, T0);
        blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "start": [ { "character": "team" } ] } ]"""), T0);
        var hunt = Empty();
        hunt.AddScene("Mine", null, SceneMedium.Virtual, null, T0);
        hunt.SetCharacters(J("""[ { "id": "mum", "name": "Mum" } ]"""), T0); // a real role, so "team" is not a place any more

        hunt.AddFragment(blueprint, T0);

        Assert.Empty(Assert.Single(hunt.Items).Start);
    }

    [Fact]
    public void What_was_lifted_and_added_plays()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.A, s.B).Blueprint;
        var hunt = Empty();
        hunt.AddFragment(blueprint, T0);

        // The added copy has no dangling ids: nothing the validator can see is unknown.
        Assert.DoesNotContain(PlanValidator.Validate(hunt), i => i.Code is "item.unknown" or "rule.unknown-puzzle" or "rule.unknown-scene");

        var session = Session.Start(hunt, "ABC234", T0);
        Assert.NotNull(session);
    }

    [Fact]
    public void A_scene_in_the_snapshot_of_a_game_is_the_copy_not_the_blueprint()
    {
        var s = Hunt3();
        var blueprint = Lift(s, s.B).Blueprint;
        var hunt = Empty();
        hunt.AddFragment(blueprint, T0);

        using var doc = JsonDocument.Parse(PlayContent.Snapshot(hunt));
        var sceneId = doc.RootElement.GetProperty("scenes")[0].GetProperty("id").GetString();

        Assert.Equal(hunt.Scenes[0].Id.ToString(), sceneId);
        Assert.NotEqual(blueprint.Scenes[0].Id.ToString(), sceneId);
    }
}

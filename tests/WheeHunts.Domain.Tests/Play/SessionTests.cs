using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

public class SessionTests
{
    private static void AssertCode(string code, Action act) =>
        Assert.Equal(code, Assert.Throws<DomainException>(act).Code);

    private static (Session Session, Device Device, PlayFixtures Fixtures) Started()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();
        return (session, session.Join("hash-1", T0), f);
    }

    private static string[] BlockIds(PlayerView view) => view.Scene!.Blocks.Select(b => b.Id).ToArray();

    // --- Starting and joining ---

    [Fact]
    public void A_new_session_is_active_and_has_a_pinned_snapshot_and_a_join_code()
    {
        var f = new PlayFixtures();

        var session = f.StartSession("K7M3QZ");

        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.Equal("K7M3QZ", session.JoinCode);
        Assert.Equal(1, session.Version);
        Assert.Equal(PlayFixtures.Owner, session.OwnerId);
        Assert.Contains("Welcome", session.SnapshotJson);
    }

    [Fact]
    public void A_blueprint_without_scenes_cannot_be_played()
    {
        var empty = Blueprint.Create(PlayFixtures.Owner, "Tom", null, null, T0);

        AssertCode("hunt.blueprint.empty", () => Session.Start(Guid.NewGuid(), empty, "ABC234", T0));
    }

    [Fact]
    public void A_blueprint_without_characters_gets_one_implicit_team_character_and_phones_start_as_it()
    {
        var (session, device, _) = Started();

        var view = session.View(device, T0);

        Assert.Equal("team", device.CharacterId);
        Assert.Equal("Holdet", view.Character!.Name); // the blueprint is Danish
        Assert.Empty(view.Characters); // nothing to pick: the phone already is the team
    }

    [Fact]
    public void With_several_characters_a_phone_must_choose_before_it_can_play()
    {
        var f = new PlayFixtures(twoCharacters: true);
        var session = f.StartSession();
        var device = session.Join("h", T0);

        Assert.Null(device.CharacterId);
        AssertCode("play.character.required", () => session.OpenScene(device, f.Hall.Id.ToString(), T0));

        session.ChooseCharacter(device, "thief");
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        Assert.Equal("Tyven", session.View(device, T0).Character!.Name);
    }

    [Fact]
    public void Choosing_an_unknown_character_is_rejected()
    {
        var f = new PlayFixtures(twoCharacters: true);
        var session = f.StartSession();

        AssertCode("play.character.unknown", () => session.ChooseCharacter(session.Join("h", T0), "wizard"));
    }

    [Fact]
    public void A_session_holds_a_limited_number_of_phones()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();
        for (var i = 0; i < Session.MaxDevices; i++) session.Join($"h{i}", T0);

        AssertCode("play.session.full", () => session.Join("one-too-many", T0));
    }

    [Fact]
    public void The_snapshot_is_pinned_so_editing_the_blueprint_does_not_change_a_running_game()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""[ { "id": "intro", "type": "text", "config": { "text": "Changed" } } ]"""), T0);

        var view = session.View(device, T0);
        Assert.Equal(["intro", "gate"], BlockIds(view));
        Assert.Equal("Welcome", (string?)view.Scene!.Blocks[0].Content["text"]);
    }

    // --- Opening scenes and what is shown ---

    [Fact]
    public void Before_any_scene_is_opened_there_is_no_scene_to_show()
    {
        var (session, device, _) = Started();

        Assert.Null(session.View(device, T0).Scene);
    }

    [Fact]
    public void Opening_a_scene_shows_its_blocks_in_order_and_hides_the_conditional_one()
    {
        var (session, device, f) = Started();

        var fired = session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var view = session.View(device, T0);

        Assert.Equal(["psst"], fired); // the "psst" rule only matters for the thief, but it still ran
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
        Assert.Equal(["intro", "gate"], BlockIds(view));
        Assert.False(view.Scene.Blocks[0].Interactive);
        Assert.True(view.Scene.Blocks[1].Interactive);
    }

    [Fact]
    public void A_block_view_never_contains_the_answer()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        var json = System.Text.Json.JsonSerializer.Serialize(session.View(device, T0));

        Assert.DoesNotContain("JULEAND", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Which word?", json);
    }

    [Fact]
    public void An_unknown_scene_is_not_found()
    {
        var (session, device, _) = Started();

        var e = Assert.Throws<DomainException>(() => session.OpenScene(device, Guid.NewGuid().ToString(), T0));

        Assert.Equal("play.scene.unknown", e.Code);
        Assert.Equal(DomainErrorKind.NotFound, e.Kind);
    }

    [Fact]
    public void Revealed_content_goes_into_the_journal_with_growing_sequence_numbers()
    {
        var (session, device, f) = Started();

        session.OpenScene(device, f.Box.Id.ToString(), T0);
        session.OpenScene(device, f.Box.Id.ToString(), T0.AddSeconds(5));

        var journal = session.View(device, T0).Journal;
        Assert.Equal([1, 2], journal.Select(j => j.Seq));
        Assert.All(journal, j => Assert.Equal(("letter", "K"), (j.Kind, j.Content)));
    }

    [Fact]
    public void A_reveal_aimed_at_one_character_is_only_seen_by_that_character()
    {
        var f = new PlayFixtures(twoCharacters: true);
        var session = f.StartSession();
        var thief = session.Join("t", T0);
        var priest = session.Join("p", T0);
        session.ChooseCharacter(thief, "thief");
        session.ChooseCharacter(priest, "priest");

        session.OpenScene(priest, f.Hall.Id.ToString(), T0); // the "psst" rule names the thief

        Assert.Contains(session.View(thief, T0).Journal, j => j.Content == "Psst");
        Assert.DoesNotContain(session.View(priest, T0).Journal, j => j.Content == "Psst");
    }

    [Fact]
    public void The_journal_keeps_only_the_latest_entries_but_numbers_keep_growing()
    {
        var (session, device, f) = Started();

        for (var i = 0; i < 250; i++) session.OpenScene(device, f.Box.Id.ToString(), T0.AddSeconds(i));

        var journal = session.View(device, T0).Journal;
        Assert.Equal(200, journal.Count);
        Assert.Equal(51, journal[0].Seq);
        Assert.Equal(250, journal[^1].Seq);
    }

    // --- Puzzles ---

    [Fact]
    public void A_wrong_answer_changes_nothing_and_does_not_bump_the_version()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var version = session.Version;
        var state = session.StateJson;

        var outcome = session.Attempt(device, "gate", Text("wrong"), T0);

        Assert.Equal(new AttemptOutcome(AttemptStatus.Wrong, "wrong"), outcome);
        Assert.Equal(version, session.Version);
        Assert.Equal(state, session.StateJson);
    }

    [Fact]
    public void Solving_a_puzzle_runs_its_rules_reveals_content_and_unhides_blocks()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var version = session.Version;

        var outcome = session.Attempt(device, "gate", Text("  juleand "), T0);

        Assert.Equal(AttemptStatus.Solved, outcome.Status);
        Assert.True(session.Version > version);
        var view = session.View(device, T0);
        Assert.Equal(["intro", "gate", "secret"], BlockIds(view));
        Assert.True(view.Scene!.Blocks[1].Solved);
        Assert.Contains(view.Journal, j => j.Content == "Door opens");
        Assert.Contains(view.SceneItems, i => i is { Item: "key", Count: 1 }); // createItem defaults to the current scene
    }

    [Fact]
    public void Solving_twice_is_idempotent_and_fires_nothing_again()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        session.Attempt(device, "gate", Text("JULEAND"), T0);
        var version = session.Version;

        var again = session.Attempt(device, "gate", Text("JULEAND"), T0.AddMinutes(1));

        Assert.Equal(new AttemptOutcome(AttemptStatus.Solved, "already-solved"), again);
        Assert.Equal(version, session.Version);
        Assert.Single(session.View(device, T0).Journal, j => j.Content == "Door opens");
        Assert.Equal(1, session.View(device, T0).SceneItems.Single(i => i.Item == "key").Count);
    }

    [Fact]
    public void A_puzzle_solved_by_one_phone_is_solved_for_everyone()
    {
        var (session, mette, f) = Started();
        var jens = session.Join("hash-2", T0);
        session.OpenScene(mette, f.Hall.Id.ToString(), T0);
        session.OpenScene(jens, f.Hall.Id.ToString(), T0);

        session.Attempt(mette, "gate", Text("JULEAND"), T0);

        Assert.True(session.View(jens, T0).Scene!.Blocks.Single(b => b.Id == "gate").Solved);
        Assert.Equal(["intro", "gate", "secret"], BlockIds(session.View(jens, T0)));
    }

    [Fact]
    public void A_puzzle_in_another_scene_cannot_be_attempted()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Box.Id.ToString(), T0);

        AssertCode("play.puzzle.not-here", () => session.Attempt(device, "gate", Text("JULEAND"), T0));
    }

    [Fact]
    public void A_puzzle_cannot_be_attempted_before_any_scene_is_opened()
    {
        var (session, device, _) = Started();

        AssertCode("play.puzzle.not-here", () => session.Attempt(device, "gate", Text("JULEAND"), T0));
    }

    [Fact]
    public void A_hidden_block_answers_like_a_block_that_is_not_there()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        AssertCode("play.puzzle.not-here", () => session.Attempt(device, "secret", Text("x"), T0));
    }

    [Fact]
    public void A_display_block_takes_no_attempts()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        AssertCode("play.puzzle.not-interactive", () => session.Attempt(device, "intro", Text("x"), T0));
    }

    [Fact]
    public void A_malformed_attempt_is_rejected_without_a_trace()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var version = session.Version;

        AssertCode("play.attempt.invalid", () => session.Attempt(device, "gate", J("""{ "not": "a string" }"""), T0));

        Assert.Equal(version, session.Version);
    }

    // --- Items ---

    private static (Session Session, Device Device, PlayFixtures F) WithKeyOnTheFloor()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        session.Attempt(device, "gate", Text("JULEAND"), T0);
        return (session, device, f);
    }

    [Fact]
    public void Items_can_be_taken_from_the_floor_and_dropped_again()
    {
        var (session, device, _) = WithKeyOnTheFloor();

        session.Take(device, "key");
        var carrying = session.View(device, T0);
        Assert.Contains(carrying.Inventory, i => i is { Item: "key", Count: 1 });
        Assert.Empty(carrying.SceneItems);

        session.Drop(device, "key");
        var dropped = session.View(device, T0);
        Assert.Empty(dropped.Inventory);
        Assert.Contains(dropped.SceneItems, i => i is { Item: "key", Count: 1 });
    }

    [Theory]
    [InlineData("ghost", 1)]
    [InlineData("key", 2)]
    [InlineData("key", 0)]
    [InlineData("key", -1)]
    public void Taking_what_is_not_there_is_rejected_and_changes_nothing(string item, int count)
    {
        var (session, device, _) = WithKeyOnTheFloor();
        var version = session.Version;

        var e = Assert.Throws<DomainException>(() => session.Take(device, item, count));

        Assert.Equal("play.items.unavailable", e.Code);
        Assert.Equal(DomainErrorKind.Conflict, e.Kind);
        Assert.Equal(version, session.Version);
    }

    [Fact]
    public void Dropping_what_is_not_carried_is_rejected()
    {
        var (session, device, _) = WithKeyOnTheFloor();

        AssertCode("play.items.unavailable", () => session.Drop(device, "key"));
    }

    [Fact]
    public void Items_belong_to_characters_but_the_floor_is_shared()
    {
        var f = new PlayFixtures(twoCharacters: true);
        var session = f.StartSession();
        var thief = session.Join("t", T0);
        var priest = session.Join("p", T0);
        session.ChooseCharacter(thief, "thief");
        session.ChooseCharacter(priest, "priest");
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Hall.Id.ToString(), T0);
        session.Attempt(thief, "gate", Text("JULEAND"), T0);

        session.Take(thief, "key");

        Assert.Single(session.View(thief, T0).Inventory);
        Assert.Empty(session.View(priest, T0).Inventory);
        Assert.Empty(session.View(priest, T0).SceneItems); // the thief took it from the shared floor
        AssertCode("play.items.unavailable", () => session.Take(priest, "key"));
    }

    [Fact]
    public void Two_phones_playing_the_same_character_share_one_inventory()
    {
        var (session, mette, f) = Started();
        var jens = session.Join("hash-2", T0);
        session.OpenScene(mette, f.Hall.Id.ToString(), T0);
        session.OpenScene(jens, f.Hall.Id.ToString(), T0);
        session.Attempt(mette, "gate", Text("JULEAND"), T0);

        session.Take(jens, "key");

        Assert.Contains(session.View(mette, T0).Inventory, i => i.Item == "key");
    }

    [Fact]
    public void Using_an_item_runs_the_rules_for_it()
    {
        var (session, device, _) = WithKeyOnTheFloor();
        session.Take(device, "key");
        var sceneId = session.View(device, T0).Scene!.Id;

        var fired = session.UseItem(device, "key", new(UseTargetKind.Scene, sceneId), T0);

        Assert.Equal(["use-key"], fired);
        var view = session.View(device, T0);
        Assert.Empty(view.Inventory); // the rule consumed it
        Assert.Contains(view.Journal, j => j.Content == "Click");
    }

    [Fact]
    public void An_item_that_is_not_carried_cannot_be_used()
    {
        var (session, device, _) = WithKeyOnTheFloor(); // lying on the floor, not carried
        var sceneId = session.View(device, T0).Scene!.Id;

        AssertCode("play.items.unavailable", () => session.UseItem(device, "key", new(UseTargetKind.Scene, sceneId), T0));
    }

    [Fact]
    public void An_item_cannot_be_used_on_something_that_is_not_here()
    {
        var (session, device, f) = WithKeyOnTheFloor();
        session.Take(device, "key");

        AssertCode("play.use.not-here", () => session.UseItem(device, "key", new(UseTargetKind.Scene, f.Box.Id.ToString()), T0));
        AssertCode("play.use.not-here", () => session.UseItem(device, "key", new(UseTargetKind.Puzzle, "box-text"), T0));
    }

    // --- Ending ---

    [Fact]
    public void An_ended_session_rejects_every_action_but_can_still_be_viewed()
    {
        var (session, device, f) = Started();
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        session.End(T0.AddHours(1));

        Assert.Equal(SessionStatus.Ended, session.Status);
        Assert.Equal(T0.AddHours(1), session.EndedAt);
        AssertCode("play.session.ended", () => session.OpenScene(device, f.Box.Id.ToString(), T0));
        AssertCode("play.session.ended", () => session.Attempt(device, "gate", Text("x"), T0));
        AssertCode("play.session.ended", () => session.Take(device, "key"));
        AssertCode("play.session.ended", () => session.Join("late", T0));
        AssertCode("play.session.ended", () => session.End(T0));
        Assert.Equal(SessionStatus.Ended, session.View(device, T0).Status);
    }

    [Fact]
    public void Every_shared_change_bumps_the_version_so_concurrent_writers_are_detected()
    {
        var (session, device, f) = Started();
        var v0 = session.Version;

        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var v1 = session.Version;
        session.Attempt(device, "gate", Text("JULEAND"), T0);
        var v2 = session.Version;
        session.Take(device, "key");
        var v3 = session.Version;

        Assert.True(v0 < v1 && v1 < v2 && v2 < v3);
    }
}

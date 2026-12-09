using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// One scan to play: the join code and the "new session" code both land a phone in the start scene. A phone that must
/// choose a role is shown the start scene and enters it when it chooses. Hunts limit how many games anonymous phones can
/// start, and games that nobody touches can be told apart from busy ones.
/// </summary>
public class OneScanEntryTests
{
    private const string Picker = """{ "id": "pick", "type": "character-picker", "config": {} }""";

    private static readonly DateTimeOffset T1 = T0.AddMinutes(1);

    private static string[] Journal(Session session, Device device) =>
        session.View(device, T1).Journal.Select(j => j.Content ?? "").ToArray();

    private static string[] Picked(PlayerView view) =>
        view.Scene!.Blocks.Single(b => b.Id == "pick").Content["characters"]!.AsArray().Select(c => (string)c!["id"]!).ToArray();

    /// <summary>The roles thief and priest, and a picker in the start scene (the Hall).</summary>
    private static PlayFixtures TwoRoles()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Picker}, {{ \"id\": \"gate\", \"type\": \"code-word\", \"config\": {{ \"answer\": \"JULEAND\" }} }} ]"), T0);
        return f;
    }

    // =========================== Arriving ===========================

    [Fact]
    public void With_no_roles_a_phone_arrives_in_the_start_scene_as_the_default_role_and_the_scene_opens()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();

        var device = session.Arrive("h1", T0);
        var view = session.View(device, T1);

        Assert.Equal("team", view.Character!.Id);
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
        Assert.True(session.Version > 1); // opening the scene changed the game
    }

    [Fact]
    public void With_one_pickable_role_a_phone_arrives_as_that_role_in_the_start_scene()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J("""[ { "id": "kid", "name": "Kid" } ]"""), T0);
        var session = f.StartSession();

        var device = session.Arrive("h1", T0);

        var view = session.View(device, T1);
        Assert.Equal("kid", view.Character!.Id);
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
    }

    [Fact]
    public void A_phone_that_must_choose_is_shown_the_start_scene_with_the_roles_to_pick_but_has_not_entered_it()
    {
        var f = TwoRoles();
        var session = f.StartSession();

        var device = session.Arrive("h1", T0);
        var view = session.View(device, T1);

        Assert.Null(view.Character);
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
        Assert.Equal(["thief", "priest"], Picked(view));
        Assert.Empty(Journal(session, device)); // the scene has not opened: the rule that greets the thief has not run
    }

    [Fact]
    public void Choosing_a_role_enters_the_start_scene_as_that_role_and_runs_its_rules()
    {
        var f = TwoRoles();
        var session = f.StartSession();
        var device = session.Arrive("h1", T0);

        session.ChooseCharacter(device, "thief", T1);

        var view = session.View(device, T1);
        Assert.Equal("thief", view.Character!.Id);
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
        Assert.Contains("Psst", Journal(session, device)); // the rule that greets the thief on opening the Hall ran
    }

    [Fact]
    public void The_old_way_of_choosing_does_not_enter_a_scene()
    {
        var f = TwoRoles();
        var session = f.StartSession();
        var device = session.Arrive("h1", T0);

        session.ChooseCharacter(device, "thief");

        Assert.Empty(Journal(session, device));
    }

    [Fact]
    public void A_role_that_has_moved_to_another_scene_is_not_on_offer_in_the_start_scene_until_it_is_brought_back()
    {
        var f = TwoRoles();
        var session = f.StartSession();
        var first = session.Arrive("h1", T0);
        session.ChooseCharacter(first, "thief", T0);
        session.OpenScene(first, f.Box.Id.ToString(), T0); // the thief walks off to the Box
        var second = session.Arrive("h2", T0);

        Assert.Equal(["priest"], Picked(session.View(second, T1))); // only the role that is here
        Assert.Equal(["priest"], session.View(second, T1).Characters.Select(c => c.Id));
        Assert.Equal("play.character.elsewhere", Assert.Throws<DomainException>(() => session.ChooseCharacter(second, "thief", T1)).Code);
        Assert.Null(session.View(second, T1).Character); // refused, and nothing changed

        session.OpenScene(first, f.Hall.Id.ToString(), T1); // the thief comes back to the start scene
        Assert.Equal(["thief", "priest"], Picked(session.View(second, T1)));

        session.ChooseCharacter(second, "thief", T1);

        Assert.Equal(f.Hall.Id.ToString(), session.View(second, T1).Scene!.Id);
        Assert.Equal("thief", session.View(second, T1).Character!.Id);
        // The Hall greets the thief each time it opens: when the thief arrived and when it came back. Taking the role over
        // is not the Hall opening, so there is no third greeting.
        Assert.Equal(2, Journal(session, second).Count(j => j == "Psst"));
    }

    [Fact]
    public void A_role_can_be_handed_over_in_the_start_scene_and_a_third_new_role_taken()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetCharacters(J("""[ { "id": "thief", "name": "Tyven" }, { "id": "priest", "name": "Præsten" }, { "id": "kid", "name": "Barnet" } ]"""), T0);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Picker} ]"), T0);
        var session = f.StartSession();
        var holder = session.Arrive("h1", T0);
        session.ChooseCharacter(holder, "thief", T0);
        session.OpenScene(holder, f.Box.Id.ToString(), T0); // the thief is away from the start scene
        var newcomer = session.Arrive("h2", T0);
        Assert.DoesNotContain("thief", Picked(session.View(newcomer, T1)));

        session.OpenScene(holder, f.Hall.Id.ToString(), T1); // brought back to the start scene
        session.ChooseCharacter(newcomer, "thief", T1); // handed over
        session.ChooseCharacter(holder, "kid", T1); // and the first player takes a third, new role

        Assert.Equal("thief", session.View(newcomer, T1).Character!.Id);
        Assert.Equal("kid", session.View(holder, T1).Character!.Id);
        Assert.Equal(f.Hall.Id.ToString(), session.View(holder, T1).Scene!.Id);
    }

    [Fact]
    public void A_phone_away_from_the_start_scene_cannot_take_a_new_role_until_it_is_back()
    {
        var f = TwoRoles();
        var session = f.StartSession();
        var device = session.Arrive("h1", T0);
        session.ChooseCharacter(device, "thief", T0);
        session.OpenScene(device, f.Box.Id.ToString(), T0);

        Assert.Equal("play.character.elsewhere", Assert.Throws<DomainException>(() => session.ChooseCharacter(device, "priest", T1)).Code);
    }

    [Fact]
    public void A_late_phone_on_the_default_role_joins_the_team_where_it_is_and_does_not_reopen_the_start_scene()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();
        var first = session.Arrive("h1", T0);
        session.OpenScene(first, f.Box.Id.ToString(), T0);

        var late = session.Arrive("h2", T1);

        Assert.Equal(f.Box.Id.ToString(), session.View(late, T1).Scene!.Id);
        Assert.Single(Journal(session, late), "K"); // the box opened once
    }

    [Fact]
    public void A_role_that_starts_in_a_scene_cannot_be_chosen_from_the_landing()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J($$"""[ { "id": "priest", "name": "Præsten" }, { "id": "kid", "name": "Kid" }, { "id": "thief", "name": "Tyven", "startScene": "{{f.Box.Id}}" } ]"""), T0);
        var session = f.StartSession();
        var device = session.Arrive("h1", T0);

        var e = Assert.Throws<DomainException>(() => session.ChooseCharacter(device, "thief", T1));

        Assert.Equal("play.character.elsewhere", e.Code);
        Assert.Null(session.View(device, T1).Character);
    }

    [Fact]
    public void A_phone_with_no_role_cannot_play_even_though_it_can_see_the_start_scene()
    {
        var f = TwoRoles();
        var session = f.StartSession();
        var device = session.Arrive("h1", T0);
        var version = session.Version;

        Assert.Equal("play.character.required", Assert.Throws<DomainException>(() => session.Attempt(device, "gate", Text("JULEAND"), T1)).Code);
        Assert.Equal("play.character.required", Assert.Throws<DomainException>(() => session.OpenScene(device, f.Box.Id.ToString(), T1)).Code);
        Assert.Equal(version, session.Version);
    }

    [Fact]
    public void Nobody_can_arrive_in_a_game_that_has_ended_or_is_full()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();
        for (var i = 0; i < Session.MaxDevices; i++)
        {
            session.Arrive($"h{i}", T0);
        }

        Assert.Equal("play.session.full", Assert.Throws<DomainException>(() => session.Arrive("late", T0)).Code);
        Assert.Equal(Session.MaxDevices, session.Devices.Count);

        session.End(T1);
        Assert.Equal("play.session.ended", Assert.Throws<DomainException>(() => session.Arrive("later", T1)).Code);
    }

    // =========================== Idle games ===========================

    [Fact]
    public void A_game_counts_from_when_it_started_and_every_kind_of_play_moves_it_forward()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();
        Assert.Equal(T0, session.LastActivityAt);

        var device = session.Arrive("h1", T0.AddMinutes(1));
        Assert.Equal(T0.AddMinutes(1), session.LastActivityAt);

        session.Attempt(device, "gate", Text("wrong"), T0.AddMinutes(2)); // a wrong answer is still play
        Assert.Equal(T0.AddMinutes(2), session.LastActivityAt);

        session.OpenScene(device, f.Box.Id.ToString(), T0.AddMinutes(3));
        Assert.Equal(T0.AddMinutes(3), session.LastActivityAt);

        session.Touch(T0.AddMinutes(1)); // never backwards
        Assert.Equal(T0.AddMinutes(3), session.LastActivityAt);
    }

    [Fact]
    public void An_active_game_is_idle_after_the_timeout_and_an_ended_one_never_is()
    {
        var f = new PlayFixtures();
        var session = f.StartSession();

        Assert.False(session.IsIdle(T0.AddHours(11), Session.DefaultIdleTimeout));
        Assert.True(session.IsIdle(T0.AddHours(12), Session.DefaultIdleTimeout));

        session.Touch(T0.AddHours(11));
        Assert.False(session.IsIdle(T0.AddHours(12), Session.DefaultIdleTimeout));

        session.End(T0.AddHours(13));
        Assert.False(session.IsIdle(T0.AddHours(40), Session.DefaultIdleTimeout));
    }

    // =========================== The hunt's start code ===========================

    private static Hunt FinishedHunt()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var scene = hunt.AddScene("Start", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(scene.Id, J("""[ { "id": "hello", "type": "text", "config": { "text": "Hi" } } ]"""), T0);
        return hunt;
    }

    [Fact]
    public void A_hunt_has_a_random_start_token_that_can_be_replaced_and_defaults_to_five_games()
    {
        var hunt = FinishedHunt();
        var first = hunt.StartToken;

        Assert.Matches("^[A-Za-z0-9_-]{22}$", first);
        Assert.NotEqual(first, FinishedHunt().StartToken);
        Assert.Equal(5, hunt.MaxActiveSessions);

        var entries = hunt.EntryPoints.Select(e => e.Token).ToList();
        hunt.RegenerateStartToken(T1);

        Assert.NotEqual(first, hunt.StartToken);
        Assert.Equal(T1, hunt.UpdatedAt);
        Assert.Equal(entries, hunt.EntryPoints.Select(e => e.Token)); // the scene cards are untouched
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(51)]
    public void The_game_limit_must_be_between_one_and_fifty(int max)
    {
        var hunt = FinishedHunt();

        Assert.Equal("hunt.sessions.max", Assert.Throws<DomainException>(() => hunt.SetMaxActiveSessions(max, T1)).Code);
        Assert.Equal(5, hunt.MaxActiveSessions);
    }

    [Fact]
    public void A_finished_hunt_starts_a_game_from_the_code()
    {
        var hunt = FinishedHunt();

        var session = hunt.StartFromCode(0, "ABC234", T0);

        Assert.Equal(hunt.Id, session.HuntId);
        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.Equal("ABC234", session.JoinCode);
    }

    [Fact]
    public void An_unfinished_hunt_cannot_be_started_from_the_code_and_says_how_much_is_left()
    {
        var hunt = FinishedHunt();
        hunt.SetSceneBlocks(hunt.Scenes[0].Id, J("""
            [ { "id": "photo", "type": "image", "config": { "image": { "kind": "none" }, "alt": "x" } },
              { "id": "gate", "type": "code-word", "config": { "answer": "" } } ]
            """), T0);

        var e = Assert.Throws<DomainException>(() => hunt.StartFromCode(0, "ABC234", T0));

        Assert.Equal(("play.start.incomplete", DomainErrorKind.Conflict), (e.Code, e.Kind));
        Assert.Equal(2, e.Parameters["count"]);
    }

    [Fact]
    public void The_hunt_the_author_plays_without_the_gate_still_starts_unfinished()
    {
        var hunt = FinishedHunt();
        hunt.SetSceneBlocks(hunt.Scenes[0].Id, J("""[ { "id": "photo", "type": "image", "config": { "image": { "kind": "none" }, "alt": "x" } } ]"""), T0);

        var session = Session.Start(hunt, "ABC234", T0); // the author's own test run

        Assert.Equal(SessionStatus.Active, session.Status);
    }

    [Fact]
    public void With_several_roles_a_hunt_is_not_finished_until_the_start_scene_has_a_role_picker()
    {
        var hunt = FinishedHunt();
        hunt.SetCharacters(J("""[ { "id": "mum", "name": "Mum" }, { "id": "kid", "name": "Kid" } ]"""), T0);

        Assert.Equal("play.start.incomplete", Assert.Throws<DomainException>(() => hunt.StartFromCode(0, "ABC234", T0)).Code);

        hunt.SetSceneBlocks(hunt.Scenes[0].Id, J($"[ {Picker} ]"), T0);
        Assert.NotNull(hunt.StartFromCode(0, "ABC234", T0));
    }

    [Fact]
    public void A_hunt_that_already_has_its_games_running_refuses_one_more()
    {
        var hunt = FinishedHunt();
        hunt.SetMaxActiveSessions(2, T0);

        Assert.NotNull(hunt.StartFromCode(1, "ABC234", T0));
        var e = Assert.Throws<DomainException>(() => hunt.StartFromCode(2, "ABC234", T0));

        Assert.Equal(("play.start.limit", DomainErrorKind.Conflict), (e.Code, e.Kind));
        Assert.Equal(2, e.Parameters["max"]);
    }

    [Fact]
    public void An_empty_hunt_cannot_be_started()
    {
        var hunt = Hunt.Create(Owner, "Tom", null, null, T0);

        Assert.Equal("hunt.empty", Assert.Throws<DomainException>(() => hunt.StartFromCode(0, "ABC234", T0)).Code);
    }
}

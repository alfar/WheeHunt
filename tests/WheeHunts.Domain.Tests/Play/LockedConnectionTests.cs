using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Connections can be enforced (a scene can only be entered from a scene that leads to it) and can carry an unlock
/// condition. The rules are checked when a phone opens a scene, and a phone is only ever told "locked", not why.
/// </summary>
public class LockedConnectionTests
{
    private const string Open = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";

    /// <summary>
    /// Scenes A (the start), B, C and D. A to B is enforced, B to C is enforced and unlocks when the hunt state "open" is
    /// true, A to D is not enforced. Solving the code word "gate" in A sets "open".
    /// </summary>
    private sealed class Plan
    {
        public Blueprint Blueprint { get; }
        public Scene A { get; }
        public Scene B { get; }
        public Scene C { get; }
        public Scene D { get; }
        public Connection AB { get; }
        public Connection BC { get; }

        public Plan()
        {
            Blueprint = Blueprint.Create(Owner, "Plan", null, "da", T0);
            A = Blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
            B = Blueprint.AddScene("B", null, SceneMedium.Virtual, null, T0);
            C = Blueprint.AddScene("C", null, SceneMedium.Virtual, null, T0);
            D = Blueprint.AddScene("D", null, SceneMedium.Virtual, null, T0);
            AB = Blueprint.Connect(A.Id, B.Id, enforced: true, T0);
            BC = Blueprint.Connect(B.Id, C.Id, enforced: true, T0, J(Open));
            Blueprint.Connect(A.Id, D.Id, enforced: false, T0);
            Blueprint.SetSceneBlocks(A.Id, J("""[ { "id": "gate", "type": "code-word", "config": { "answer": "SESAM" } } ]"""), T0);
            Blueprint.SetRules(J("""
                { "interactions": [
                  { "id": "open", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                    "effects": [ { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": true } ] } ] }
                """), T0);
        }

        public (Session Session, Device Phone) Play()
        {
            var session = Session.Start(Guid.NewGuid(), Blueprint, "ABC234", T0);
            return (session, session.Join("p", T0));
        }
    }

    private static void AssertCode(string code, Action act) => Assert.Equal(code, Assert.Throws<DomainException>(act).Code);

    // --- saving a connection ---

    [Fact]
    public void An_enforced_connection_can_carry_an_unlock_condition()
    {
        var plan = new Plan();

        Assert.True(plan.BC.Enforced);
        Assert.IsType<StateCondition>(plan.BC.UnlockWhen);
        Assert.Null(plan.AB.UnlockWhen);
    }

    [Fact]
    public void A_condition_needs_an_enforced_connection_and_nothing_is_added_without_it()
    {
        var f = new PlayFixtures();

        var e = Assert.Throws<DomainException>(() => f.Blueprint.Connect(f.Hall.Id, f.Box.Id, enforced: false, T0, J(Open)));

        Assert.Equal("connection.unlock.not-enforced", e.Code);
        Assert.Empty(f.Blueprint.Connections);
    }

    [Fact]
    public void An_invalid_condition_is_rejected_with_the_path_and_nothing_is_added()
    {
        var f = new PlayFixtures();

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.Connect(f.Hall.Id, f.Box.Id, enforced: true, T0, J("""{ "type": "weather" }""")));

        Assert.Equal(("rules.unknown-type", "$.unlockWhen.type"), (e.Code, e.Path));
        Assert.Empty(f.Blueprint.Connections);
    }

    [Fact]
    public void A_connection_is_updated_in_one_step_and_a_bad_update_changes_nothing()
    {
        var plan = new Plan();
        var before = plan.BC.UnlockWhenJson;

        Assert.Throws<RuleParseException>(() => plan.Blueprint.SetConnection(plan.BC.Id, true, J("""{ "type": "state" }"""), T0.AddHours(1)));
        Assert.Throws<DomainException>(() => plan.Blueprint.SetConnection(plan.BC.Id, false, J(Open), T0.AddHours(1)));

        Assert.Equal(before, plan.BC.UnlockWhenJson);
        Assert.True(plan.BC.Enforced);
        Assert.Equal(T0, plan.Blueprint.UpdatedAt);

        plan.Blueprint.SetConnection(plan.BC.Id, true, null, T0.AddHours(1));
        Assert.Null(plan.BC.UnlockWhenJson);
        Assert.Equal(T0.AddHours(1), plan.Blueprint.UpdatedAt);
    }

    [Fact]
    public void Turning_enforcement_off_drops_the_condition_and_turning_it_on_keeps_it()
    {
        var plan = new Plan();

        plan.Blueprint.SetConnectionEnforced(plan.BC.Id, true, T0);
        Assert.NotNull(plan.BC.UnlockWhenJson);

        plan.Blueprint.SetConnectionEnforced(plan.BC.Id, false, T0);
        Assert.Null(plan.BC.UnlockWhenJson);
        Assert.False(plan.BC.Enforced);
    }

    [Fact]
    public void An_unlock_condition_has_a_size_limit()
    {
        var f = new PlayFixtures();
        var huge = string.Join(",", Enumerable.Range(0, 800).Select(_ => Open));

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.Connect(f.Hall.Id, f.Box.Id, enforced: true, T0, J($$"""{ "type": "all", "of": [ {{huge}} ] }""")));

        Assert.Equal("$.unlockWhen", e.Path);
    }

    // --- enforcement while playing ---

    [Fact]
    public void A_phone_that_has_not_been_anywhere_can_open_the_start_scene_and_scenes_nothing_enforced_points_at()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();

        session.OpenScene(phone, plan.D.Id.ToString(), T0); // an unenforced connection gates nothing

        Assert.Equal(plan.D.Id.ToString(), session.View(phone, T0).Scene!.Id);
        var other = session.Join("o", T0);
        session.OpenScene(other, plan.A.Id.ToString(), T0);
        Assert.Equal(plan.A.Id.ToString(), session.View(other, T0).Scene!.Id);
    }

    [Fact]
    public void A_scene_behind_an_enforced_connection_cannot_be_opened_from_nowhere_or_from_the_wrong_scene_and_nothing_changes()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();
        var version = session.Version;

        AssertCode("play.scene.not-reachable", () => session.OpenScene(phone, plan.B.Id.ToString(), T0)); // never been anywhere
        session.OpenScene(phone, plan.D.Id.ToString(), T0);
        var after = session.Version;
        AssertCode("play.scene.not-reachable", () => session.OpenScene(phone, plan.B.Id.ToString(), T0)); // D does not lead to B

        Assert.True(after > version);
        Assert.Equal(after, session.Version); // the refusals changed nothing
        Assert.Equal(plan.D.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void The_way_through_an_enforced_connection_is_open_from_the_scene_it_leaves()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();
        session.OpenScene(phone, plan.A.Id.ToString(), T0);

        session.OpenScene(phone, plan.B.Id.ToString(), T0);

        Assert.Equal(plan.B.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void A_locked_connection_stays_closed_until_its_condition_holds()
    {
        var plan = new Plan();
        plan.Blueprint.SetCharacters(J("""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B" } ]"""), T0);
        var session = Session.Start(Guid.NewGuid(), plan.Blueprint, "ABC234", T0);
        var phone = session.Join("p", T0);
        session.ChooseCharacter(phone, "a");
        session.OpenScene(phone, plan.A.Id.ToString(), T0);
        session.OpenScene(phone, plan.B.Id.ToString(), T0);

        var e = Assert.Throws<DomainException>(() => session.OpenScene(phone, plan.C.Id.ToString(), T0));

        Assert.Equal(("play.scene.locked", DomainErrorKind.Conflict), (e.Code, e.Kind));
        Assert.DoesNotContain("open", e.Message); // a phone is told it is locked, never the rule
        Assert.Equal(plan.B.Id.ToString(), session.View(phone, T0).Scene!.Id);

        // Another phone solves the gate in A, which sets the state the lock waits for.
        var helper = session.Join("h", T0);
        session.ChooseCharacter(helper, "b");
        session.OpenScene(helper, plan.A.Id.ToString(), T0);
        session.Attempt(helper, "gate", Text("sesam"), T0);

        session.OpenScene(phone, plan.C.Id.ToString(), T0);
        Assert.Equal(plan.C.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void A_scene_cannot_be_skipped_to_by_a_locked_connection_from_another_scene()
    {
        var plan = new Plan();
        plan.Blueprint.SetCharacters(J("""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B" } ]"""), T0);
        var session = Session.Start(Guid.NewGuid(), plan.Blueprint, "ABC234", T0);
        var phone = session.Join("p", T0);
        session.ChooseCharacter(phone, "a");
        session.OpenScene(phone, plan.A.Id.ToString(), T0);
        var helper = session.Join("h", T0);
        session.ChooseCharacter(helper, "b");
        session.OpenScene(helper, plan.A.Id.ToString(), T0);
        session.Attempt(helper, "gate", Text("sesam"), T0); // the lock on B to C now holds

        // A has no connection to C: the open lock does not let anyone in from A.
        AssertCode("play.scene.not-reachable", () => session.OpenScene(phone, plan.C.Id.ToString(), T0));
    }

    [Fact]
    public void Opening_the_scene_you_are_in_is_always_allowed()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();
        session.OpenScene(phone, plan.A.Id.ToString(), T0);
        session.OpenScene(phone, plan.B.Id.ToString(), T0);

        session.OpenScene(phone, plan.B.Id.ToString(), T0); // scanned twice

        Assert.Equal(plan.B.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void A_scene_with_two_ways_in_opens_from_either_and_one_open_way_is_enough()
    {
        var plan = new Plan();
        var e = plan.Blueprint.AddScene("E", null, SceneMedium.Virtual, null, T0);
        plan.Blueprint.Connect(plan.D.Id, e.Id, enforced: true, T0);                  // open from D
        plan.Blueprint.Connect(plan.A.Id, e.Id, enforced: true, T0, J(Open));         // locked from A
        var (session, phone) = plan.Play();
        session.OpenScene(phone, plan.A.Id.ToString(), T0);

        AssertCode("play.scene.locked", () => session.OpenScene(phone, e.Id.ToString(), T0)); // only the locked way leads from A

        session.OpenScene(phone, plan.D.Id.ToString(), T0);
        session.OpenScene(phone, e.Id.ToString(), T0); // D leads to E with no condition
        Assert.Equal(e.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void Roles_have_their_own_position_so_one_role_cannot_use_the_way_another_has_opened()
    {
        var plan = new Plan();
        plan.Blueprint.SetCharacters(J("""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B" } ]"""), T0);
        var session = Session.Start(Guid.NewGuid(), plan.Blueprint, "ABC234", T0);
        var first = session.Join("1", T0);
        var second = session.Join("2", T0);
        session.ChooseCharacter(first, "a");
        session.ChooseCharacter(second, "b");
        session.OpenScene(first, plan.A.Id.ToString(), T0);

        AssertCode("play.scene.not-reachable", () => session.OpenScene(second, plan.B.Id.ToString(), T0)); // b has not been to A
    }

    [Fact]
    public void A_game_started_before_connections_were_snapshotted_is_not_gated()
    {
        var plan = new Plan();
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(PlayContent.Snapshot(plan.Blueprint))!.AsObject();
        snapshot.Remove("connections");

        Assert.Empty(PlayContent.Parse(snapshot.ToJsonString()).Connections);
        Assert.Equal(3, PlayContent.Parse(PlayContent.Snapshot(plan.Blueprint)).Connections.Count);
    }

    [Fact]
    public void A_game_keeps_the_connections_it_started_with()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();

        plan.Blueprint.Disconnect(plan.AB.Id, T0); // edited after the game began
        session.OpenScene(phone, plan.A.Id.ToString(), T0);

        session.OpenScene(phone, plan.B.Id.ToString(), T0);
        Assert.Equal(plan.B.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    // --- inspecting ---

    [Fact]
    public void The_inspection_says_open_not_reachable_or_locked_and_why_for_the_author()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();

        Assert.Equal(SceneAccess.NotReachable, session.InspectScene(phone, plan.B.Id.ToString(), T0).Access);

        session.OpenScene(phone, plan.A.Id.ToString(), T0);
        session.OpenScene(phone, plan.B.Id.ToString(), T0);
        var locked = session.InspectScene(phone, plan.C.Id.ToString(), T0);

        Assert.Equal(SceneAccess.Locked, locked.Access);
        var why = Assert.Single(locked.Why!.FailedLeaves());
        Assert.Contains("hunt/open", why.Description);
        Assert.Equal(SceneAccess.Open, session.InspectScene(phone, plan.B.Id.ToString(), T0).Access);
        Assert.Null(session.InspectScene(phone, plan.B.Id.ToString(), T0).Why);
    }

    [Fact]
    public void Inspecting_does_not_move_anybody_or_change_the_game()
    {
        var plan = new Plan();
        var (session, phone) = plan.Play();
        session.OpenScene(phone, plan.A.Id.ToString(), T0);
        var version = session.Version;
        var state = session.StateJson;

        session.InspectScene(phone, plan.B.Id.ToString(), T0);
        session.InspectScene(phone, plan.C.Id.ToString(), T0);

        Assert.Equal((version, state), (session.Version, session.StateJson));
    }
}

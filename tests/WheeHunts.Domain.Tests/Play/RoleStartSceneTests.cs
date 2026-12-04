using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// A role can start in a Scene. It is already there when the game starts, and it cannot be picked at the start.
/// When no role can be picked, a phone plays the default role ("team") until it swaps to a real one in play.
/// </summary>
public class RoleStartSceneTests
{
    private const string Picker = """{ "id": "pick", "type": "character-picker", "config": {} }""";

    private static BlockView Block(PlayerView view, string id) => view.Scene!.Blocks.Single(b => b.Id == id);

    private static string[] Listed(Session session, Device device) =>
        Block(session.View(device, T0), "pick").Content["characters"]!.AsArray().Select(c => (string)c!["id"]!).ToArray();

    /// <summary>A plan with the roles thief (starts in the Box) and priest (starts nowhere), and a picker in both scenes.</summary>
    private static PlayFixtures ThiefStartsInTheBox()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Picker} ]"), T0);
        f.Blueprint.SetSceneBlocks(f.Box.Id, J("""[ { "id": "pick2", "type": "character-picker", "config": {} } ]"""), T0);
        f.Blueprint.SetCharacters(J($$"""
            [ { "id": "thief", "name": "Tyven", "startScene": "{{f.Box.Id}}" },
              { "id": "priest", "name": "Præsten" } ]
            """), T0);
        return f;
    }

    // --- parsing ---

    [Fact]
    public void A_role_can_name_the_scene_it_starts_in()
    {
        var f = new PlayFixtures();

        f.Blueprint.SetCharacters(J($$"""[ { "id": "thief", "name": "Tyven", "startScene": "{{f.Box.Id}}", "attributes": { "level": 2 } } ]"""), T0);

        var thief = f.Blueprint.Characters.Single();
        Assert.Equal(f.Box.Id.ToString(), thief.StartScene);
        Assert.Equal(2, thief.Attributes["level"].GetInt32());
    }

    [Theory]
    [InlineData("""{ "id": "a", "name": "A", "startScene": "not-a-guid" }""", "rules.invalid-value", "$[0].startScene")]
    [InlineData("""{ "id": "a", "name": "A", "startScene": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }""", "rules.invalid-value", "$[0].startScene")] // not a scene here
    [InlineData("""{ "id": "a", "name": "A", "startScene": 7 }""", "rules.invalid-value", "$[0].startScene")]
    [InlineData("""{ "id": "team", "name": "Holdet" }""", "rules.invalid-value", "$[0].id")] // reserved for the default role
    public void An_invalid_start_scene_or_the_reserved_id_is_rejected_and_changes_nothing(string role, string code, string path)
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J("""[ { "id": "keep", "name": "Kept" } ]"""), T0);

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetCharacters(J($"[ {role} ]"), T0.AddHours(1)));

        Assert.Equal((code, path), (e.Code, e.Path));
        Assert.Equal(["keep"], f.Blueprint.Characters.Select(c => c.Id));
        Assert.Equal(T0, f.Blueprint.UpdatedAt);
    }

    [Fact]
    public void Removing_the_scene_a_role_starts_in_makes_it_start_nowhere_and_keeps_everything_else()
    {
        var f = ThiefStartsInTheBox();
        f.Blueprint.SetCharacters(J($$"""
            [ { "id": "thief", "name": "Tyven", "startScene": "{{f.Box.Id}}", "attributes": { "role": "thief", "level": 2, "sneaky": true } },
              { "id": "priest", "name": "Præsten", "startScene": "{{f.Hall.Id}}" } ]
            """), T0);

        f.Blueprint.RemoveScene(f.Box.Id, T0.AddMinutes(1));

        var thief = f.Blueprint.Characters[0];
        Assert.Null(thief.StartScene);
        Assert.Equal("Tyven", thief.Name);
        Assert.Equal("thief", thief.Attributes["role"].GetString());
        Assert.Equal(2, thief.Attributes["level"].GetInt32());
        Assert.True(thief.Attributes["sneaky"].GetBoolean());
        Assert.Equal(f.Hall.Id.ToString(), f.Blueprint.Characters[1].StartScene);
    }

    [Fact]
    public void Removing_a_scene_nobody_starts_in_leaves_the_roles_document_alone()
    {
        var f = ThiefStartsInTheBox();
        var before = f.Blueprint.CharactersJson;

        f.Blueprint.RemoveScene(f.Hall.Id, T0);

        Assert.Equal(before, f.Blueprint.CharactersJson);
    }

    // --- the start of a game ---

    [Fact]
    public void A_role_that_starts_in_a_scene_is_there_from_the_start_and_cannot_be_picked()
    {
        var f = ThiefStartsInTheBox();
        var session = f.StartSession();
        var phone = session.Join("p", T0); // two roles but only one can be picked: the phone is the priest

        Assert.Equal("priest", phone.CharacterId);
        var other = session.Join("o", T0);
        Assert.Equal(["priest"], session.View(other, T0).Characters.Select(c => c.Id));
    }

    [Fact]
    public void With_several_roles_to_pick_from_only_those_that_start_nowhere_are_offered()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J($$"""
            [ { "id": "a", "name": "A" }, { "id": "b", "name": "B", "startScene": "{{f.Box.Id}}" }, { "id": "c", "name": "C" } ]
            """), T0);
        var session = f.StartSession();
        var phone = session.Join("p", T0);

        var view = session.View(phone, T0);

        Assert.Null(phone.CharacterId);
        Assert.Equal(["a", "c"], view.Characters.Select(c => c.Id));
    }

    [Fact]
    public void A_phone_without_a_role_is_refused_a_role_that_starts_in_a_scene_and_stays_without_a_role()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J($$"""
            [ { "id": "a", "name": "A" }, { "id": "b", "name": "B", "startScene": "{{f.Box.Id}}" }, { "id": "c", "name": "C" } ]
            """), T0);
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        var version = session.Version;

        var e = Assert.Throws<DomainException>(() => session.ChooseCharacter(phone, "b"));

        Assert.Equal("play.character.elsewhere", e.Code);
        Assert.Null(phone.CharacterId);
        Assert.Equal(version, session.Version);
        session.ChooseCharacter(phone, "a"); // the others are fine
        Assert.Equal("a", phone.CharacterId);
    }

    [Fact]
    public void The_roles_start_where_the_plan_says_so_and_the_others_nowhere()
    {
        var f = ThiefStartsInTheBox();
        var session = f.StartSession();
        var priest = session.Join("p", T0);
        session.OpenScene(priest, f.Hall.Id.ToString(), T0);

        // The picker in the hall does not offer the thief: the thief is in the box.
        Assert.Equal(["priest"], Listed(session, priest));
        Assert.Contains("\"thief\":\"" + f.Box.Id + "\"", session.StateJson.Replace(" ", ""));
    }

    // --- the default role ---

    private static PlayFixtures EveryRoleStartsInAScene()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Picker} ]"), T0);
        f.Blueprint.SetCharacters(J($$"""
            [ { "id": "thief", "name": "Tyven", "startScene": "{{f.Hall.Id}}" },
              { "id": "priest", "name": "Præsten", "startScene": "{{f.Box.Id}}" } ]
            """), T0);
        return f;
    }

    [Fact]
    public void When_every_role_starts_in_a_scene_the_phone_plays_the_default_role_and_has_nothing_to_pick()
    {
        var f = EveryRoleStartsInAScene();
        var session = f.StartSession();

        var phone = session.Join("p", T0);
        var view = session.View(phone, T0);

        Assert.Equal("team", phone.CharacterId);
        Assert.Equal("Holdet", view.Character!.Name); // the plan is Danish
        Assert.Empty(view.Characters);
    }

    [Fact]
    public void The_default_role_reaches_a_real_role_through_the_picker_of_the_scene_it_opens()
    {
        var f = EveryRoleStartsInAScene();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        // The thief starts in the hall, so the picker offers it (and the phone's own default role, marked as current).
        Assert.Equal(["team", "thief"], Listed(session, phone).Order());
        session.ChooseCharacter(phone, "thief");

        Assert.Equal("thief", phone.CharacterId);
        Assert.Equal(f.Hall.Id.ToString(), session.View(phone, T0).Scene!.Id);
    }

    [Fact]
    public void The_default_role_cannot_swap_to_a_role_that_starts_in_another_scene()
    {
        var f = EveryRoleStartsInAScene();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);

        Assert.Equal("play.character.elsewhere", Assert.Throws<DomainException>(() => session.ChooseCharacter(phone, "priest")).Code);
    }

    [Fact]
    public void Nobody_can_go_back_to_the_default_role_once_they_have_a_real_one_and_it_is_never_listed()
    {
        var f = EveryRoleStartsInAScene();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        session.ChooseCharacter(phone, "thief");

        Assert.Equal("play.character.unknown", Assert.Throws<DomainException>(() => session.ChooseCharacter(phone, "team")).Code);
        Assert.DoesNotContain("team", Listed(session, phone));
        Assert.DoesNotContain("Holdet", Block(session.View(phone, T0), "pick").Content.ToJsonString());
    }

    [Fact]
    public void A_phone_without_a_role_cannot_choose_the_default_role_when_there_are_roles_to_pick()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J("""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B" } ]"""), T0);
        var session = f.StartSession();
        var phone = session.Join("p", T0);

        Assert.Equal("play.character.unknown", Assert.Throws<DomainException>(() => session.ChooseCharacter(phone, "team")).Code);
    }

    [Fact]
    public void With_one_pickable_role_the_phone_starts_as_it_even_if_other_roles_start_in_scenes()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetCharacters(J($$"""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B", "startScene": "{{f.Box.Id}}" } ]"""), T0);

        Assert.Equal("a", f.StartSession().Join("p", T0).CharacterId);
    }

    // --- the default role is shared, and what it carries is put down when someone leaves it ---

    private const string Gate = """{ "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } }""";
    private const string Pick = """{ "id": "pick", "type": "character-picker", "config": {} }""";

    /// <summary>Every role starts in a scene, and the team (the default role) carries two ropes.</summary>
    private static PlayFixtures TeamStartsWithRopes()
    {
        var f = EveryRoleStartsInAScene();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Gate}, {Pick} ]"), T0);
        f.Blueprint.SetItems(J("""[ { "id": "rope", "name": "Rope", "start": [ { "character": "team", "count": 2 } ] } ]"""), T0);
        return f;
    }

    [Fact]
    public void The_default_role_can_carry_things_so_a_team_can_share_an_inventory()
    {
        var f = TeamStartsWithRopes();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        session.Attempt(phone, "gate", Text("juleand"), T0); // the fixture's rules put a key on the floor

        session.Take(phone, "key");

        Assert.Equal([("key", 1), ("rope", 2)], session.View(phone, T0).Inventory.Select(i => (i.Item, i.Count)).Order());
    }

    [Fact]
    public void Swapping_out_of_the_default_role_puts_everything_it_carried_on_the_floor_of_its_scene()
    {
        var f = TeamStartsWithRopes();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        session.Attempt(phone, "gate", Text("juleand"), T0);
        session.Take(phone, "key");

        session.ChooseCharacter(phone, "thief");

        var view = session.View(phone, T0);
        Assert.Empty(view.Inventory); // the thief starts with nothing
        Assert.Equal([("key", 1), ("rope", 2)], view.SceneItems.Select(i => (i.Item, i.Count)).Order());
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id);
    }

    [Fact]
    public void What_was_put_down_can_be_picked_up_by_the_new_role()
    {
        var f = TeamStartsWithRopes();
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        session.ChooseCharacter(phone, "thief");

        session.Take(phone, "rope", 2);

        Assert.Equal([("rope", 2)], session.View(phone, T0).Inventory.Select(i => (i.Item, i.Count)));
        Assert.Empty(session.View(phone, T0).SceneItems);
    }

    [Fact]
    public void The_floor_is_shared_so_a_phone_still_on_the_default_role_sees_what_was_put_down()
    {
        var f = TeamStartsWithRopes();
        var session = f.StartSession();
        var leaving = session.Join("a", T0);
        var staying = session.Join("b", T0);
        session.OpenScene(leaving, f.Hall.Id.ToString(), T0);
        session.OpenScene(staying, f.Hall.Id.ToString(), T0);

        session.ChooseCharacter(leaving, "thief");

        var view = session.View(staying, T0);
        Assert.Equal("team", staying.CharacterId);
        Assert.Empty(view.Inventory); // the team's shared inventory went to the floor for everyone on it
        Assert.Equal([("rope", 2)], view.SceneItems.Select(i => (i.Item, i.Count)));
    }

    [Fact]
    public void Swapping_between_real_roles_puts_nothing_down_and_a_failed_swap_changes_nothing()
    {
        var f = TeamStartsWithRopes();
        f.Blueprint.SetItems(J("""[ { "id": "rope", "name": "Rope", "start": [ { "character": "team", "count": 2 } ] } ]"""), T0);
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        var version = session.Version;

        // The priest starts in the box, so the team cannot swap to it, and its ropes stay with it.
        Assert.Equal("play.character.elsewhere", Assert.Throws<DomainException>(() => session.ChooseCharacter(phone, "priest")).Code);
        Assert.Equal(version, session.Version);
        Assert.Equal(2, session.View(phone, T0).Inventory.Single().Count);

        // After a real swap, a swap back and forth between real roles drops nothing more.
        session.ChooseCharacter(phone, "thief");
        session.Take(phone, "rope");
        var after = session.Version;
        session.ChooseCharacter(phone, "thief"); // choosing the same role again
        Assert.Equal(after, session.Version);
        Assert.Equal(1, session.View(phone, T0).Inventory.Single().Count);
    }

    [Fact]
    public void In_a_plan_without_roles_the_team_is_the_only_role_and_keeps_what_it_carries()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Gate} ]"), T0);
        var session = f.StartSession();
        var phone = session.Join("p", T0);
        session.OpenScene(phone, f.Hall.Id.ToString(), T0);
        session.Attempt(phone, "gate", Text("juleand"), T0);
        session.Take(phone, "key");

        session.ChooseCharacter(phone, "team"); // the only role there is: nothing is put down

        Assert.Equal("key", session.View(phone, T0).Inventory.Single().Item);
        Assert.Empty(session.View(phone, T0).SceneItems);
    }
}

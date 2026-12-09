using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Where items lie when a game starts (on a Scene's floor, or with a Character), and which roles a phone may swap to.
/// </summary>
public class StartingItemsAndSwitchingTests
{
    private static string Inventory = """{ "id": "bag", "type": "inventory", "config": {} }""";
    private static string Floor = """{ "id": "floor", "type": "room-items", "config": {} }""";
    private static string Picker = """{ "id": "pick", "type": "character-picker", "config": {} }""";

    private static BlockView Block(PlayerView view, string id) => view.Scene!.Blocks.Single(b => b.Id == id);

    // --- starting places: parsing ---

    [Fact]
    public void An_item_can_start_on_a_scenes_floor_and_with_a_character()
    {
        var f = new PlayFixtures(twoCharacters: true);

        f.Blueprint.SetItems(J($$"""
            [ { "id": "key", "name": "Key", "start": [ { "scene": "{{f.Hall.Id}}", "count": 2 }, { "character": "thief" } ] } ]
            """), T0);

        var start = f.Blueprint.Items.Single().Start;
        Assert.Equal([new ItemPlacement(f.Hall.Id.ToString(), null, 2), new ItemPlacement(null, "thief", 1)], start);
    }

    [Fact]
    public void Without_roles_an_item_can_start_with_the_implicit_team()
    {
        var f = new PlayFixtures();

        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key", "start": [ { "character": "team" } ] } ]"""), T0);

        Assert.Equal("team", f.Blueprint.Items.Single().Start.Single().CharacterId);
    }

    [Theory]
    [InlineData("""{ "count": 1 }""", "rules.invalid-value", "$[0].start[0]")]                             // neither
    [InlineData("""{ "scene": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b", "character": "thief" }""", "rules.invalid-value", "$[0].start[0]")] // both
    [InlineData("""{ "scene": "not-a-guid" }""", "rules.invalid-value", "$[0].start[0].scene")]
    [InlineData("""{ "character": "a b" }""", "rules.invalid-value", "$[0].start[0].character")]
    [InlineData("""{ "character": "thief", "count": 0 }""", "rules.invalid-value", "$[0].start[0].count")]
    [InlineData("""{ "character": "thief", "count": 100 }""", "rules.invalid-value", "$[0].start[0].count")]
    [InlineData("""{ "character": "thief", "count": 1.5 }""", "rules.invalid-value", "$[0].start[0].count")]
    [InlineData("""{ "character": "thief", "colour": "red" }""", "rules.unknown-property", "$[0].start[0].colour")]
    [InlineData("""{ "character": "wizard" }""", "rules.invalid-value", "$[0].start[0].character")]       // not one of the roles
    [InlineData("""{ "scene": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }""", "rules.invalid-value", "$[0].start[0].scene")] // not a scene here
    public void Invalid_starting_places_are_rejected_with_a_code_and_the_path_and_change_nothing(string place, string code, string path)
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetItems(J("""[ { "id": "keep", "name": "Kept" } ]"""), T0);

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetItems(J($$"""[ { "id": "key", "name": "Key", "start": [ {{place}} ] } ]"""), T0.AddHours(1)));

        Assert.Equal((code, path), (e.Code, e.Path));
        Assert.Equal(["keep"], f.Blueprint.Items.Select(i => i.Id));
        Assert.Equal(T0, f.Blueprint.UpdatedAt);
    }

    [Fact]
    public void The_same_place_twice_for_one_item_is_rejected()
    {
        var f = new PlayFixtures(twoCharacters: true);

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetItems(J("""
            [ { "id": "key", "name": "Key", "start": [ { "character": "thief" }, { "character": "thief", "count": 2 } ] } ]
            """), T0));

        Assert.Equal(("rules.duplicate-id", "$[0].start[1]"), (e.Code, e.Path));
    }

    [Fact]
    public void An_item_can_have_at_most_twenty_places()
    {
        var f = new PlayFixtures(twoCharacters: true);
        var scenes = Enumerable.Range(0, ItemParser.MaxPlacementsPerItem + 1).Select(_ => f.Blueprint.AddScene("S", null, SceneMedium.Virtual, null, T0).Id);
        var places = string.Join(",", scenes.Select(id => $$"""{ "scene": "{{id}}" }"""));

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetItems(J($$"""[ { "id": "key", "name": "Key", "start": [ {{places}} ] } ]"""), T0));

        Assert.Equal("$[0].start", e.Path);
    }

    // --- starting places follow the plan ---

    [Fact]
    public void Removing_a_scene_drops_the_places_in_it_and_keeps_the_rest()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetItems(J($$"""
            [ { "id": "key", "name": "Key", "start": [ { "scene": "{{f.Box.Id}}" }, { "scene": "{{f.Hall.Id}}", "count": 3 }, { "character": "thief" } ] },
              { "id": "coin", "name": "Coin" } ]
            """), T0);

        f.Blueprint.RemoveScene(f.Box.Id, T0.AddMinutes(1));

        var items = f.Blueprint.Items;
        Assert.Equal([new ItemPlacement(f.Hall.Id.ToString(), null, 3), new ItemPlacement(null, "thief", 1)], items[0].Start);
        Assert.Equal("Key", items[0].Name);
        Assert.Empty(items[1].Start);
    }

    [Fact]
    public void Replacing_the_roles_drops_the_places_of_roles_that_are_gone()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetItems(J("""
            [ { "id": "key", "name": "Key", "start": [ { "character": "thief" }, { "character": "priest" } ] } ]
            """), T0);

        f.Blueprint.SetCharacters(J("""[ { "id": "priest", "name": "Præsten" } ]"""), T0);

        Assert.Equal("priest", f.Blueprint.Items.Single().Start.Single().CharacterId);
    }

    [Fact]
    public void Removing_a_scene_that_holds_no_starting_items_leaves_the_items_document_alone()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Key" } ]"""), T0);
        var before = f.Blueprint.ItemsJson;

        f.Blueprint.RemoveScene(f.Box.Id, T0);

        Assert.Equal(before, f.Blueprint.ItemsJson);
    }

    [Fact]
    public void An_icon_description_and_places_survive_the_pruning()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetItems(J($$"""
            [ { "id": "key", "name": "Key", "description": "Shiny.", "icon": { "kind": "url", "url": "https://e.test/k.png" },
                "start": [ { "scene": "{{f.Box.Id}}" }, { "character": "thief", "count": 2 } ] } ]
            """), T0);

        f.Blueprint.RemoveScene(f.Box.Id, T0);

        var key = f.Blueprint.Items.Single();
        Assert.Equal("Shiny.", key.Description);
        Assert.Equal("https://e.test/k.png", key.Icon!.Value.GetProperty("url").GetString());
        Assert.Equal(new ItemPlacement(null, "thief", 2), key.Start.Single());
    }

    // --- starting places: playing ---

    [Fact]
    public void A_new_game_starts_with_the_items_on_the_floor_and_in_the_inventories()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetItems(J($$"""
            [ { "id": "key", "name": "Key", "start": [ { "scene": "{{f.Hall.Id}}", "count": 2 } ] },
              { "id": "rope", "name": "Rope", "start": [ { "character": "thief", "count": 3 } ] } ]
            """), T0);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Inventory}, {Floor} ]"), T0);
        var session = f.StartSession();
        var thief = session.Join("t", T0);
        var priest = session.Join("p", T0);
        session.ChooseCharacter(thief, "thief");
        session.ChooseCharacter(priest, "priest");
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Hall.Id.ToString(), T0);

        var thiefView = session.View(thief, T0);
        var priestView = session.View(priest, T0);

        Assert.Equal([("rope", 3)], thiefView.Inventory.Select(i => (i.Item, i.Count)));
        Assert.Empty(priestView.Inventory); // the rope is the thief's alone
        Assert.Equal([("key", 2)], thiefView.SceneItems.Select(i => (i.Item, i.Count)));
        Assert.Equal([("key", 2)], priestView.SceneItems.Select(i => (i.Item, i.Count))); // the floor is shared
        Assert.Equal("Rope", (string?)Block(thiefView, "bag").Content["items"]![0]!["name"]);
    }

    [Fact]
    public void Items_on_a_scene_only_show_where_that_scene_is_and_can_be_taken_from_the_floor()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetItems(J($$"""[ { "id": "key", "name": "Key", "start": [ { "scene": "{{f.Box.Id}}" } ] } ]"""), T0);
        var session = f.StartSession();
        var device = session.Join("h", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        Assert.Empty(session.View(device, T0).SceneItems);

        session.OpenScene(device, f.Box.Id.ToString(), T0);
        session.Take(device, "key");

        Assert.Equal("key", session.View(device, T0).Inventory.Single().Item);
    }

    [Fact]
    public void Without_roles_the_team_starts_with_its_items()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetItems(J("""[ { "id": "rope", "name": "Rope", "start": [ { "character": "team", "count": 2 } ] } ]"""), T0);
        var session = f.StartSession();
        var device = session.Join("h", T0);

        Assert.Equal([("rope", 2)], session.View(device, T0).Inventory.Select(i => (i.Item, i.Count)));
    }

    [Fact]
    public void Changing_the_plan_afterwards_does_not_change_what_a_running_game_started_with()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetItems(J("""[ { "id": "rope", "name": "Rope", "start": [ { "character": "team" } ] } ]"""), T0);
        var session = f.StartSession();
        var device = session.Join("h", T0);

        f.Blueprint.SetItems(J("[]"), T0);

        Assert.Equal("rope", session.View(device, T0).Inventory.Single().Item);
    }

    // --- switching roles ---

    private static (Session Session, Device Thief, Device Priest, PlayFixtures F) TwoRoles()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Picker} ]"), T0);
        var session = f.StartSession();
        var thief = session.Join("t", T0);
        var priest = session.Join("p", T0);
        session.ChooseCharacter(thief, "thief");
        session.ChooseCharacter(priest, "priest");
        return (session, thief, priest, f);
    }

    private static string[] Listed(Session session, Device device) =>
        Block(session.View(device, T0), "pick").Content["characters"]!.AsArray().Select(c => (string)c!["id"]!).ToArray();

    [Fact]
    public void A_phone_can_swap_to_a_role_that_is_in_the_same_scene()
    {
        var (session, thief, priest, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Hall.Id.ToString(), T0);

        session.ChooseCharacter(thief, "priest");

        Assert.Equal("priest", thief.CharacterId);
        Assert.Equal(f.Hall.Id.ToString(), session.View(thief, T0).Scene!.Id); // still in the hall
    }

    [Fact]
    public void A_phone_cannot_swap_to_a_role_that_is_in_another_scene_and_stays_where_it_is()
    {
        var (session, thief, priest, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Box.Id.ToString(), T0);
        var version = session.Version;

        var e = Assert.Throws<DomainException>(() => session.ChooseCharacter(thief, "priest"));

        Assert.Equal("play.character.elsewhere", e.Code);
        Assert.Equal(DomainErrorKind.Conflict, e.Kind);
        Assert.Equal("thief", thief.CharacterId);
        Assert.Equal(f.Hall.Id.ToString(), session.View(thief, T0).Scene!.Id);
        Assert.Equal(version, session.Version);
    }

    [Fact]
    public void A_role_that_has_not_entered_any_scene_is_in_the_start_scene_so_a_phone_there_can_swap_to_it()
    {
        var (session, thief, _, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0); // the Hall is the start scene; the priest has not opened anything

        session.ChooseCharacter(thief, "priest");

        Assert.Equal("priest", thief.CharacterId);
    }

    [Fact]
    public void A_role_that_has_not_entered_any_scene_is_not_where_a_phone_in_another_scene_is()
    {
        var (session, thief, _, f) = TwoRoles();
        session.OpenScene(thief, f.Box.Id.ToString(), T0); // away from the start scene

        Assert.Equal("play.character.elsewhere", Assert.Throws<DomainException>(() => session.ChooseCharacter(thief, "priest")).Code);
    }

    [Fact]
    public void Swapping_to_a_role_that_has_not_been_anywhere_enters_the_start_scene_as_that_role()
    {
        var (session, thief, _, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);

        session.ChooseCharacter(thief, "priest", T0);

        var view = session.View(thief, T0);
        Assert.Equal("priest", view.Character!.Id);
        Assert.Equal(f.Hall.Id.ToString(), view.Scene!.Id); // not left without a place
    }

    [Fact]
    public void Two_roles_that_are_both_nowhere_yet_can_be_swapped()
    {
        var (session, thief, _, _) = TwoRoles();

        session.ChooseCharacter(thief, "priest");

        Assert.Equal("priest", thief.CharacterId);
    }

    [Fact]
    public void Choosing_the_role_you_already_play_is_fine_and_a_phone_without_a_role_may_take_any()
    {
        var (session, thief, _, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.ChooseCharacter(thief, "thief");

        var fresh = session.Join("new", T0); // no role yet
        session.ChooseCharacter(fresh, "thief");

        Assert.Equal("thief", fresh.CharacterId);
    }

    [Fact]
    public void The_picker_lists_only_the_roles_in_the_phones_scene_and_follows_them_as_they_move()
    {
        var (session, thief, priest, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        // The priest has not been anywhere, which counts as being in the start scene (the Hall).
        Assert.Equal(["thief", "priest"], Listed(session, thief));

        session.OpenScene(priest, f.Box.Id.ToString(), T0);
        Assert.Equal(["thief"], Listed(session, thief)); // alone in the hall, so nothing to swap to

        session.OpenScene(priest, f.Hall.Id.ToString(), T0);
        Assert.Equal(["thief", "priest"], Listed(session, thief)); // brought back
    }

    [Fact]
    public void The_picker_never_names_a_role_that_is_elsewhere()
    {
        var (session, thief, priest, f) = TwoRoles();
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Box.Id.ToString(), T0);

        var json = Block(session.View(thief, T0), "pick").Content.ToJsonString();

        Assert.DoesNotContain("priest", json);
        Assert.DoesNotContain("Præsten", json);
    }
}

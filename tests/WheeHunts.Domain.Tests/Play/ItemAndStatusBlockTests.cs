using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Item definitions on the Blueprint (name, description, icon) and the status blocks that show the state of the
/// game: current character, character picker, inventory and room items.
/// </summary>
public class ItemAndStatusBlockTests
{
    private const string MediaId = "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";

    private static string Status(string id, string type, string? visibleWhen = null) =>
        $$"""{ "id": "{{id}}", "type": "{{type}}", "config": {}{{(visibleWhen is null ? "" : ", \"visibleWhen\": " + visibleWhen)}} }""";

    private static (Session Session, Device Device, PlayFixtures F) Playing(string items, string hallBlocks, bool twoCharacters = false)
    {
        var f = new PlayFixtures(twoCharacters);
        f.Blueprint.SetItems(J(items), T0);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J(hallBlocks), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        if (twoCharacters) session.ChooseCharacter(device, "thief");
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        return (session, device, f);
    }

    private static BlockView Only(PlayerView view, string id) => view.Scene!.Blocks.Single(b => b.Id == id);

    // --- item definitions ---

    [Fact]
    public void Items_are_read_with_their_name_description_and_icon()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);

        bp.SetItems(J($$"""
            [ { "id": "key", "name": "  Nøglen ", "description": "Åbner kassen.", "icon": { "kind": "asset", "mediaId": "{{MediaId}}" } },
              { "id": "coin", "name": "Mønt" },
              { "id": "tool", "name": "Skruetrækker", "icon": { "kind": "none" } } ]
            """), T0.AddMinutes(1));

        Assert.Equal(["key", "coin", "tool"], bp.Items.Select(i => i.Id));
        Assert.Equal("Nøglen", bp.Items[0].Name);
        Assert.Equal("Åbner kassen.", bp.Items[0].Description);
        Assert.Equal("asset", bp.Items[0].Icon!.Value.GetProperty("kind").GetString());
        Assert.Null(bp.Items[1].Description);
        Assert.Null(bp.Items[1].Icon);
        Assert.Equal(T0.AddMinutes(1), bp.UpdatedAt);
    }

    [Theory]
    [InlineData("nøgle", true)]
    [InlineData("Æble_2-b", true)]
    [InlineData("a b", false)]
    [InlineData("a/b", false)]
    [InlineData("a.b", false)]
    [InlineData("", false)]
    public void Item_ids_allow_letters_of_any_language_but_nothing_that_breaks_a_state_key(string id, bool valid) =>
        Assert.Equal(valid, ItemParser.IsValidId(id));

    [Fact]
    public void An_item_id_over_the_length_limit_is_rejected() =>
        Assert.False(ItemParser.IsValidId(new string('a', Identifiers.MaxLength + 1)));

    [Theory]
    [InlineData("""[ { "id": "a", "name": "A" }, { "id": "a", "name": "B" } ]""", "rules.duplicate-id", "$[1].id")]
    [InlineData("""[ { "id": "a b", "name": "A" } ]""", "rules.invalid-value", "$[0].id")]
    [InlineData("""[ { "id": "a/b", "name": "A" } ]""", "rules.invalid-value", "$[0].id")]
    [InlineData("""[ { "name": "A" } ]""", "rules.missing-property", "$[0].id")]
    [InlineData("""[ { "id": "a" } ]""", "rules.missing-property", "$[0].name")]
    [InlineData("""[ { "id": "a", "name": " " } ]""", "rules.invalid-value", "$[0].name")]
    [InlineData("""[ { "id": "a", "name": "A", "colour": "red" } ]""", "rules.unknown-property", "$[0].colour")]
    [InlineData("""[ { "id": "a", "name": "A", "icon": "https://e.test/a.png" } ]""", "rules.expected-object", "$[0].icon")]
    [InlineData("""[ { "id": "a", "name": "A", "icon": { "kind": "emoji" } } ]""", "rules.invalid-value", "$[0].icon.kind")]
    [InlineData("""[ { "id": "a", "name": "A", "icon": { "kind": "asset", "mediaId": "nope" } } ]""", "rules.invalid-value", "$[0].icon.mediaId")]
    [InlineData("""[ { "id": "a", "name": "A", "icon": { "kind": "url", "url": "javascript:alert(1)" } } ]""", "rules.invalid-value", "$[0].icon.url")]
    [InlineData("""[ { "id": "a", "name": "A", "icon": { "kind": "slot" } } ]""", "rules.invalid-value", "$[0].icon.kind")] // slots are gone
    [InlineData("""[ { "id": "a", "name": "A", "icon": { "kind": "none", "url": "/a.png" } } ]""", "rules.unknown-property", "$[0].icon.url")]
    [InlineData("""{ "id": "a" }""", "rules.expected-array", "$")]
    public void Invalid_items_are_rejected_with_a_code_and_the_path(string items, string code, string path)
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        bp.SetItems(J("""[ { "id": "keep", "name": "Kept" } ]"""), T0);

        var e = Assert.Throws<RuleParseException>(() => bp.SetItems(J(items), T0.AddHours(1)));

        Assert.Equal(code, e.Code);
        Assert.Equal(path, e.Path);
        Assert.Equal(["keep"], bp.Items.Select(i => i.Id)); // a rejected document changes nothing
        Assert.Equal(T0, bp.UpdatedAt);
    }

    [Fact]
    public void Names_and_descriptions_have_a_length_limit_and_so_does_the_list()
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);

        Assert.Equal("$[0].name", Assert.Throws<RuleParseException>(() => bp.SetItems(J($$"""[ { "id": "a", "name": "{{new string('x', ItemParser.MaxNameLength + 1)}}" } ]"""), T0)).Path);
        Assert.Equal("$[0].description", Assert.Throws<RuleParseException>(() => bp.SetItems(J($$"""[ { "id": "a", "name": "A", "description": "{{new string('x', ItemParser.MaxDescriptionLength + 1)}}" } ]"""), T0)).Path);

        var many = string.Join(",", Enumerable.Range(0, ItemParser.MaxItems + 1).Select(i => $$"""{ "id": "i{{i}}", "name": "N" }"""));
        Assert.Equal("$", Assert.Throws<RuleParseException>(() => bp.SetItems(J($"[{many}]"), T0)).Path);
    }

    // --- what the view shows for an item ---

    [Fact]
    public void A_defined_item_shows_its_name_description_and_icon_and_an_undefined_one_shows_its_id()
    {
        var (session, device, _) = Playing(
            $$"""[ { "id": "key", "name": "Guldnøglen", "description": "Den glimter.", "icon": { "kind": "url", "url": "https://e.test/key.png" } } ]""",
            "[ " + Status("inv", "inventory") + ", " + Status("floor", "room-items") + ", { \"id\": \"gate\", \"type\": \"code-word\", \"config\": { \"answer\": \"JULEAND\" } } ]");
        session.Attempt(device, "gate", Text("juleand"), T0); // the fixture's rules put a "key" on the floor

        var stack = session.View(device, T0).SceneItems.Single();

        Assert.Equal(("key", "Guldnøglen", "Den glimter."), (stack.Item, stack.Name, stack.Description));
        Assert.Equal("https://e.test/key.png", (string?)stack.Icon!["url"]);
        var shown = Only(session.View(device, T0), "floor").Content["items"]![0]!;
        Assert.Equal("Guldnøglen", (string?)shown["name"]);
        Assert.Equal("https://e.test/key.png", (string?)shown["icon"]!["url"]);
    }

    [Fact]
    public void An_item_the_blueprint_does_not_define_still_works_and_shows_its_id_as_its_name()
    {
        var (session, device, _) = Playing("[]", "[ " + Status("floor", "room-items") + ", { \"id\": \"gate\", \"type\": \"code-word\", \"config\": { \"answer\": \"JULEAND\" } } ]");
        session.Attempt(device, "gate", Text("juleand"), T0);

        var shown = Only(session.View(device, T0), "floor").Content["items"]![0]!;

        Assert.Equal("key", (string?)shown["item"]);
        Assert.Equal("key", (string?)shown["name"]);
        Assert.Null(shown["icon"]);
        Assert.Null(shown["description"]);
    }

    [Fact]
    public void An_icon_that_is_an_uploaded_image_is_left_for_the_host_to_turn_into_an_address()
    {
        var (session, device, _) = Playing(
            $$"""[ { "id": "key", "name": "Nøgle", "icon": { "kind": "asset", "mediaId": "{{MediaId}}" } } ]""",
            "[ " + Status("floor", "room-items") + ", { \"id\": \"gate\", \"type\": \"code-word\", \"config\": { \"answer\": \"JULEAND\" } } ]");
        session.Attempt(device, "gate", Text("juleand"), T0);

        var view = session.View(device, T0);

        Assert.Equal(MediaId, (string?)view.SceneItems.Single().Icon!["mediaId"]);
        Assert.Equal(MediaId, (string?)Only(view, "floor").Content["items"]![0]!["icon"]!["mediaId"]);
    }

    [Fact]
    public void An_item_with_no_icon_yet_shows_no_image()
    {
        var (session, device, _) = Playing(
            """[ { "id": "key", "name": "Nøgle", "icon": { "kind": "none" } } ]""",
            "[ { \"id\": \"gate\", \"type\": \"code-word\", \"config\": { \"answer\": \"JULEAND\" } } ]");
        session.Attempt(device, "gate", Text("juleand"), T0);

        Assert.Null(session.View(device, T0).SceneItems.Single().Icon);
    }

    [Fact]
    public void A_running_game_keeps_the_item_definitions_it_started_with()
    {
        var (session, device, f) = Playing(
            """[ { "id": "key", "name": "Før" } ]""",
            "[ { \"id\": \"gate\", \"type\": \"code-word\", \"config\": { \"answer\": \"JULEAND\" } } ]");
        f.Blueprint.SetItems(J("""[ { "id": "key", "name": "Efter" } ]"""), T0);
        session.Attempt(device, "gate", Text("juleand"), T0);

        Assert.Equal("Før", session.View(device, T0).SceneItems.Single().Name);
    }

    [Fact]
    public void A_snapshot_from_before_items_existed_still_loads_with_no_definitions()
    {
        var f = new PlayFixtures();
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(PlayContent.Snapshot(f.Blueprint))!.AsObject();
        snapshot.Remove("items");

        var content = PlayContent.Parse(snapshot.ToJsonString());

        Assert.Empty(content.Items);
    }

    // --- status blocks ---

    [Theory]
    [InlineData("current-character")]
    [InlineData("character-picker")]
    [InlineData("inventory")]
    [InlineData("room-items")]
    public void Status_blocks_are_display_blocks_without_settings(string type)
    {
        var blockType = PuzzleHelpers.Type(type);

        Assert.False(blockType.Interactive);
        blockType.ValidateConfig(J("{}"), "$");
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError(type, """{ "x": 1 }"""));
        var json = blockType.View(J("{}"), PuzzleHelpers.Fresh).ToJsonString(); // no facts, so nothing is named
        Assert.DoesNotContain("\"id\"", json);
        Assert.DoesNotContain("\"name\"", json);
        Assert.DoesNotContain("\"item\"", json);
    }

    [Fact]
    public void A_status_block_cannot_be_attempted()
    {
        var (session, device, _) = Playing("[]", "[ " + Status("inv", "inventory") + " ]");

        var e = Assert.Throws<DomainException>(() => session.Attempt(device, "inv", Text("x"), T0));

        Assert.Equal("play.puzzle.not-interactive", e.Code);
    }

    [Fact]
    public void The_current_character_block_names_the_role_the_phone_plays()
    {
        var (session, device, _) = Playing("[]", "[ " + Status("me", "current-character") + " ]", twoCharacters: true);

        var content = Only(session.View(device, T0), "me").Content;

        Assert.Equal("thief", (string?)content["character"]!["id"]);
        Assert.Equal("Tyven", (string?)content["character"]!["name"]);
    }

    [Fact]
    public void The_character_picker_lists_the_roles_in_this_scene_and_marks_the_one_taken()
    {
        var (session, device, f) = Playing("[]", "[ " + Status("pick", "character-picker") + " ]", twoCharacters: true);
        var other = session.Join("hash-2", T0);
        session.ChooseCharacter(other, "priest");
        session.OpenScene(other, f.Hall.Id.ToString(), T0); // the priest is in the hall too

        var content = Only(session.View(device, T0), "pick").Content;

        Assert.Equal("thief", (string?)content["currentId"]);
        Assert.Equal(["thief", "priest"], content["characters"]!.AsArray().Select(c => (string?)c!["id"]));
        Assert.DoesNotContain("attributes", content.ToJsonString()); // the rules' attributes stay on the server
    }

    [Fact]
    public void The_inventory_block_shows_what_this_character_carries_and_not_what_another_does()
    {
        var f = new PlayFixtures(twoCharacters: true);
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($$"""
            [ {{Status("inv", "inventory")}}, {{Status("floor", "room-items")}},
              { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } } ]
            """), T0);
        var session = f.StartSession();
        var thief = session.Join("t", T0);
        var priest = session.Join("p", T0);
        session.ChooseCharacter(thief, "thief");
        session.ChooseCharacter(priest, "priest");
        session.OpenScene(thief, f.Hall.Id.ToString(), T0);
        session.OpenScene(priest, f.Hall.Id.ToString(), T0);
        session.Attempt(thief, "gate", Text("JULEAND"), T0);
        Assert.Single(Only(session.View(priest, T0), "floor").Content["items"]!.AsArray()); // the floor is shared

        session.Take(thief, "key");

        Assert.Equal("key", (string?)Only(session.View(thief, T0), "inv").Content["items"]![0]!["item"]);
        Assert.Equal(1, (int?)Only(session.View(thief, T0), "inv").Content["items"]![0]!["count"]);
        Assert.Empty(Only(session.View(priest, T0), "inv").Content["items"]!.AsArray());
        Assert.Empty(Only(session.View(priest, T0), "floor").Content["items"]!.AsArray());
    }

    [Fact]
    public void A_status_block_can_be_hidden_with_visibleWhen_and_sit_inside_a_container()
    {
        var hidden = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";
        var (session, device, _) = Playing("[]", $$"""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                {{Status("inv", "inventory")}}, {{Status("floor", "room-items", hidden)}} ] } } ]
            """);

        var wrap = session.View(device, T0).Scene!.Blocks.Single();

        Assert.Equal(["inv"], wrap.Children["default"].Select(b => b.Id));
        Assert.Empty(wrap.Children["default"][0].Content["items"]!.AsArray());
    }

    [Fact]
    public void A_new_scene_has_no_blocks_so_no_status_is_shown_unless_the_author_adds_it()
    {
        var f = new PlayFixtures();
        var scene = f.Blueprint.AddScene("Tom", null, SceneMedium.Virtual, null, T0);

        Assert.Empty(scene.Blocks);
    }
}

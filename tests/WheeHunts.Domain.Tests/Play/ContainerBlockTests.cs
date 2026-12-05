using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Containers (<c>box</c>, <c>columns</c>) hold other blocks in named areas. These tests cover the limits of the
/// nesting, that a rejected document changes nothing, and what a phone sees and may do inside a container.
/// </summary>
public class ContainerBlockTests
{
    private const string Id = "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";

    private static JsonElement Typed(string answer) => PlayFixtures.Text(answer);

    private static string Text(string id) => $$"""{ "id": "{{id}}", "type": "text", "config": { "text": "x" } }""";

    private static string Box(string id, string inner) =>
        $$"""{ "id": "{{id}}", "type": "box", "config": {}, "children": { "default": [ {{inner}} ] } }""";

    private static RuleParseException Rejected(string blocks)
    {
        var bp = Blueprint.Create(Owner, "X", null, null, T0);
        var scene = bp.AddScene("S", null, SceneMedium.Virtual, null, T0);
        bp.SetSceneBlocks(scene.Id, J("""[ { "id": "keep", "type": "text", "config": { "text": "kept" } } ]"""), T0);

        var e = Assert.Throws<RuleParseException>(() => bp.SetSceneBlocks(scene.Id, J(blocks), T0.AddMinutes(1)));

        Assert.Equal(["keep"], scene.Blocks.Select(b => b.Id)); // a rejected document leaves the scene as it was
        Assert.Equal(T0, bp.UpdatedAt);
        return e;
    }

    // --- Parsing ---

    [Fact]
    public void Blocks_nest_by_area_and_flatten_in_layout_order()
    {
        var blocks = BlockParser.Parse($$"""
            [ { "id": "cols", "type": "columns", "config": {}, "children": {
                  "left": [ {{Text("l1")}}, {{Box("b", Text("inner"))}} ],
                  "right": [ {{Text("r1")}} ] } },
              {{Text("after")}} ]
            """);

        var cols = blocks[0];
        Assert.Equal(["left", "right"], cols.Children.Keys.OrderBy(k => k));
        Assert.Equal(["l1", "b"], cols.Children["left"].Select(b => b.Id));
        Assert.Equal(["cols", "l1", "b", "inner", "r1", "after"], blocks.Flatten().Select(b => b.Id));
        Assert.Empty(blocks[1].Children);
    }

    [Fact]
    public void A_container_without_children_is_fine()
    {
        var blocks = BlockParser.Parse("""
            [ { "id": "b", "type": "box", "config": { "title": "Empty", "style": "machine" } },
              { "id": "c", "type": "columns", "config": {}, "children": { "left": [] } },
              { "id": "d", "type": "divider", "config": {} } ]
            """);

        Assert.Equal(3, blocks.Count);
        Assert.All(blocks, b => Assert.All(b.Children.Values, area => Assert.Empty(area)));
    }

    /// <summary>Boxes b1..b{boxes}, each inside the previous one, with a text block "t" in the last: "t" is level boxes + 1.</summary>
    private static string Chain(int boxes)
    {
        var inner = Text("t");
        for (var i = boxes; i >= 1; i--)
        {
            inner = Box($"b{i}", inner);
        }

        return $"[ {inner} ]";
    }

    [Fact]
    public void The_deepest_level_that_is_allowed_is_accepted()
    {
        var blocks = BlockParser.Parse(Chain(BlockParser.MaxDepth - 1)); // the text is at level MaxDepth

        Assert.Equal(BlockParser.MaxDepth, blocks.Flatten().Count());
        Assert.Equal("t", blocks.Flatten().Last().Id);
    }

    [Fact]
    public void One_level_too_deep_is_rejected_with_the_path_of_the_area()
    {
        // The text would be one level past the limit: the area of the last box (level MaxDepth) may not hold anything.
        var e = Rejected(Chain(BlockParser.MaxDepth));

        var path = "$[0]" + string.Concat(Enumerable.Repeat(".children.default[0]", BlockParser.MaxDepth - 1)) + ".children.default";
        Assert.Equal("rules.invalid-value", e.Code);
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void A_box_has_a_content_area_and_an_output_area()
    {
        var blocks = BlockParser.Parse($$"""
            [ { "id": "m", "type": "box", "config": { "style": "machine" }, "children": {
                "default": [ {{Text("in")}} ], "output": [ {{Text("receipt")}} ] } } ]
            """);

        Assert.Equal(["m", "in", "receipt"], blocks.Flatten().Select(b => b.Id));
        Assert.Equal(["receipt"], blocks[0].Children["output"].Select(b => b.Id));
    }

    [Fact]
    public void Columns_have_no_output_area()
    {
        var e = Rejected("""[ { "id": "a", "type": "columns", "config": {}, "children": { "output": [] } } ]""");

        Assert.Equal("rules.invalid-value", e.Code);
        Assert.Equal("$[0].children.output", e.Path);
    }

    [Fact]
    public void Blocks_inside_containers_count_towards_the_limit_of_a_scene()
    {
        var inner = string.Join(",", Enumerable.Range(0, BlockParser.MaxBlocksPerScene).Select(i => Text($"t{i}")));

        var e = Rejected($$"""[ {{Box("a", inner)}} ]""");

        Assert.Equal("rules.invalid-value", e.Code); // 50 inside + the box itself is 51
        Assert.Equal($"$[0].children.default[{BlockParser.MaxBlocksPerScene - 1}]", e.Path);
    }

    [Fact]
    public void Exactly_the_limit_is_accepted_when_the_blocks_sit_inside_a_container()
    {
        var inner = string.Join(",", Enumerable.Range(0, BlockParser.MaxBlocksPerScene - 1).Select(i => Text($"t{i}")));

        Assert.Equal(BlockParser.MaxBlocksPerScene, BlockParser.Parse($"[ {Box("a", inner)} ]").Flatten().Count());
    }

    [Theory]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x" }, "children": { "default": [] } } ]""", "rules.not-allowed", "$[0].children.default")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "left": [] } } ]""", "rules.invalid-value", "$[0].children.left")]
    [InlineData("""[ { "id": "a", "type": "columns", "config": {}, "children": { "default": [] } } ]""", "rules.invalid-value", "$[0].children.default")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": [] } ]""", "rules.expected-object", "$[0].children")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": {} } } ]""", "rules.expected-array", "$[0].children.default")]
    [InlineData("""[ { "id": "a", "type": "divider", "config": {}, "children": { "default": [] } } ]""", "rules.not-allowed", "$[0].children.default")]
    [InlineData("""[ { "id": "a", "type": "columns", "config": {}, "children": { "left": [ { "id": "b", "type": "columns", "config": {} } ] } } ]""", "rules.not-allowed", "$[0].children.left[0].type")]
    [InlineData("""[ { "id": "a", "type": "box", "config": { "style": "neon" } } ]""", "rules.invalid-value", "$[0].config.style")]
    [InlineData("""[ { "id": "a", "type": "box", "config": { "colour": "red" } } ]""", "rules.unknown-property", "$[0].config.colour")]
    [InlineData("""[ { "id": "a", "type": "divider", "config": { "x": 1 } } ]""", "rules.unknown-property", "$[0].config.x")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": [ { "id": "b", "type": "hologram", "config": {} } ] } } ]""", "rules.unknown-type", "$[0].children.default[0].type")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": [ { "id": "b a", "type": "text", "config": { "text": "x" } } ] } } ]""", "rules.invalid-value", "$[0].children.default[0].id")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": [ { "id": "b", "type": "text", "config": {} } ] } } ]""", "rules.missing-property", "$[0].children.default[0].config.text")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": [ { "id": "b", "type": "text", "config": { "text": "x" }, "visibleWhen": { "type": "weather" } } ] } } ]""", "rules.unknown-type", "$[0].children.default[0].visibleWhen.type")]
    [InlineData("""[ { "id": "a", "type": "box", "config": {}, "children": { "default": [ { "id": "b", "type": "image", "config": { "image": { "kind": "url", "url": "javascript:alert(1)" }, "alt": "x" } } ] } } ]""", "rules.invalid-value", "$[0].children.default[0].config.image.url")]
    public void Invalid_nesting_is_rejected_with_a_code_and_the_path(string blocks, string code, string path)
    {
        var e = Rejected(blocks);

        Assert.Equal(code, e.Code);
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void A_child_may_not_reuse_the_id_of_its_parent_or_a_sibling_or_a_block_elsewhere_in_the_scene()
    {
        Assert.Equal("$[0].children.default[0].id", Rejected($"[ {Box("a", Text("a"))} ]").Path);
        Assert.Equal("$[0].children.default[1].id", Rejected($"[ {Box("a", Text("t") + "," + Text("t"))} ]").Path);
        Assert.Equal("$[1].children.default[0].id", Rejected($"[ {Text("t")}, {Box("a", Text("t"))} ]").Path);
        Assert.Equal("$[1].id", Rejected($"[ {Box("a", Text("t"))}, {Text("t")} ]").Path);
        Assert.All(
            new[] { Rejected($"[ {Box("a", Text("t"))}, {Text("t")} ]") },
            e => Assert.Equal("rules.duplicate-id", e.Code));
    }

    [Fact]
    public void Block_ids_inside_containers_are_unique_across_the_whole_blueprint()
    {
        var f = new PlayFixtures();

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetSceneBlocks(
            f.Box.Id, J($"[ {Box("holder", Text("gate"))} ]"), T0)); // "gate" is a block in the Hall

        Assert.Equal("rules.duplicate-id", e.Code);
        Assert.Equal("$[0].children.default[0].id", e.Path);
    }

    [Fact]
    public void An_id_used_inside_a_container_in_another_scene_is_taken_too()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Box.Id, J($"[ {Box("holder", Text("deep"))} ]"), T0);

        var e = Assert.Throws<RuleParseException>(() => f.Blueprint.SetSceneBlocks(
            f.Hall.Id, J("""[ { "id": "deep", "type": "text", "config": { "text": "x" } } ]"""), T0));

        Assert.Equal("rules.duplicate-id", e.Code);
        Assert.Equal("$[0].id", e.Path);
    }

    [Fact]
    public void A_rejected_nested_document_leaves_the_stored_json_untouched()
    {
        var f = new PlayFixtures();
        var before = f.Hall.BlocksJson;
        var updated = f.Blueprint.UpdatedAt;

        Assert.Throws<RuleParseException>(() => f.Blueprint.SetSceneBlocks(
            f.Hall.Id, J($"[ {Box("a", """{ "id": "bad", "type": "text", "config": {} }""")} ]"), T0.AddHours(1)));

        Assert.Equal(before, f.Hall.BlocksJson);
        Assert.Equal(updated, f.Blueprint.UpdatedAt);
    }

    [Fact]
    public void Children_survive_being_stored_and_read_back()
    {
        var f = new PlayFixtures();

        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Box("holder", Text("deep"))} ]"), T0);

        Assert.Equal(["holder", "deep"], f.Hall.Blocks.Flatten().Select(b => b.Id));
    }

    // --- Media ---

    [Fact]
    public void An_image_inside_a_container_is_found_as_a_media_reference()
    {
        var f = new PlayFixtures();
        var image = $$"""{ "id": "pic", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{Id}}" }, "alt": "x" } }""";

        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {Box("holder", image)} ]"), T0);

        Assert.Equal([Guid.Parse(Id)], MediaReferences.In(JsonDocument.Parse(f.Hall.BlocksJson).RootElement));
        // A running game keeps the picture, so the Session snapshot must carry it too (the sweep reads both).
        Assert.Contains(Id, f.StartSession().SnapshotJson);
    }

    // --- What a phone sees ---

    private static (Domain.Play.Session Session, Domain.Play.Device Device, PlayFixtures F) Playing(string hallBlocks)
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J(hallBlocks), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        return (session, device, f);
    }

    private const string OpenWhen = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";

    [Fact]
    public void The_view_nests_children_by_area()
    {
        var (session, device, _) = Playing($$"""
            [ { "id": "cols", "type": "columns", "config": {}, "children": {
                  "left": [ {{Text("l1")}} ], "right": [ {{Text("r1")}}, {{Text("r2")}} ] } } ]
            """);

        var cols = session.View(device, T0).Scene!.Blocks.Single();

        Assert.Equal("columns", cols.Type);
        Assert.False(cols.Interactive);
        Assert.Equal(["l1"], cols.Children["left"].Select(b => b.Id));
        Assert.Equal(["r1", "r2"], cols.Children["right"].Select(b => b.Id));
        Assert.Empty(cols.Children["left"][0].Children);
    }

    [Fact]
    public void A_hidden_container_hides_everything_inside_it()
    {
        var (session, device, _) = Playing($$"""
            [ { "id": "wrap", "type": "box", "config": {}, "visibleWhen": {{OpenWhen}},
                "children": { "default": [ {{Text("inside")}} ] } },
              {{Text("outside")}} ]
            """);

        var view = session.View(device, T0);

        Assert.Equal(["outside"], view.Scene!.Blocks.Select(b => b.Id));
        Assert.DoesNotContain("inside", System.Text.Json.JsonSerializer.Serialize(view)); // not even its id leaves the server
    }

    [Fact]
    public void An_output_area_with_nothing_visible_is_sent_empty_and_a_hidden_receipt_never_leaves_the_server()
    {
        var (session, device, _) = Playing($$"""
            [ { "id": "machine", "type": "box", "config": { "style": "machine" }, "children": {
                "default": [ {{Text("in")}} ],
                "output": [ { "id": "receipt", "type": "text", "config": { "text": "x" }, "visibleWhen": {{OpenWhen}} } ] } } ]
            """);

        var view = session.View(device, T0);

        var machine = view.Scene!.Blocks.Single();
        Assert.Equal(["in"], machine.Children["default"].Select(b => b.Id));
        Assert.Empty(machine.Children["output"]);
        Assert.DoesNotContain("receipt", System.Text.Json.JsonSerializer.Serialize(view));
    }

    [Fact]
    public void A_hidden_child_is_left_out_while_its_visible_sibling_stays()
    {
        var (session, device, _) = Playing($$"""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                {{Text("shown")}},
                { "id": "later", "type": "text", "config": { "text": "x" }, "visibleWhen": {{OpenWhen}} } ] } } ]
            """);

        var wrap = session.View(device, T0).Scene!.Blocks.Single();

        Assert.Equal(["shown"], wrap.Children["default"].Select(b => b.Id));
    }

    [Fact]
    public void A_puzzle_inside_a_container_can_be_solved_and_shows_as_solved()
    {
        var (session, device, _) = Playing("""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                { "id": "inner-gate", "type": "code-word", "config": { "answer": "SESAM" } } ] } } ]
            """);
        Assert.True(session.View(device, T0).Scene!.Blocks.Single().Children["default"][0].Interactive);

        var outcome = session.Attempt(device, "inner-gate", Typed("sesam"), T0);

        Assert.Equal(Domain.Puzzles.AttemptStatus.Solved, outcome.Status);
        Assert.True(session.View(device, T0).Scene!.Blocks.Single().Children["default"][0].Solved);
    }

    [Fact]
    public void A_puzzle_inside_a_hidden_container_cannot_be_attempted_and_looks_like_one_that_is_not_there()
    {
        var (session, device, _) = Playing($$"""
            [ { "id": "wrap", "type": "box", "config": {}, "visibleWhen": {{OpenWhen}}, "children": { "default": [
                { "id": "inner-gate", "type": "code-word", "config": { "answer": "SESAM" } } ] } } ]
            """);
        var version = session.Version;

        var hidden = Assert.Throws<DomainException>(() => session.Attempt(device, "inner-gate", Typed("sesam"), T0));
        var missing = Assert.Throws<DomainException>(() => session.Attempt(device, "nothing-like-it", Typed("sesam"), T0));

        Assert.Equal("play.puzzle.not-here", hidden.Code);
        Assert.Equal(missing.Code, hidden.Code);
        Assert.Equal(missing.Message, hidden.Message);
        Assert.Equal(version, session.Version);
    }

    [Fact]
    public void A_puzzle_inside_a_container_in_another_scene_cannot_be_attempted()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Box.Id, J("""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                { "id": "far-gate", "type": "code-word", "config": { "answer": "SESAM" } } ] } } ]
            """), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        Assert.Equal("play.puzzle.not-here", Assert.Throws<DomainException>(() => session.Attempt(device, "far-gate", Typed("sesam"), T0)).Code);
    }

    [Fact]
    public void An_item_can_be_used_on_a_block_inside_a_container_in_the_current_scene()
    {
        // The fixture's rules give out a key when the puzzle "gate" is solved.
        var (session, device, _) = Playing("""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [
                { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } } ] } } ]
            """);
        session.Attempt(device, "gate", Typed("juleand"), T0);
        session.Take(device, "key");

        session.UseItem(device, "key", new UseTarget(UseTargetKind.Puzzle, "gate"), T0);

        var e = Assert.Throws<DomainException>(() => session.UseItem(device, "key", new UseTarget(UseTargetKind.Puzzle, "not-here"), T0));
        Assert.Equal("play.use.not-here", e.Code);
    }
}

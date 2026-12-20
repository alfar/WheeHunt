using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// A `columns` setup block (handout section only): two areas, left and right, holding other handout blocks, so that a text can
/// sit beside a chess board. The blocks inside share the section of the block that holds them; columns do not nest; every id is
/// unique within the scene wherever it sits.
/// </summary>
public class SetupColumnsTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private const string Text = """{ "text": "A knight moves in an L." }""";
    private const string Board = """{ "pieces": [], "highlights": [] }""";

    private static string Block(string id, string type, string config, string section = "handout", string? children = null) =>
        $$"""{ "id": "{{id}}", "section": "{{section}}", "type": "{{type}}", "config": {{config}}{{(children is null ? "" : $", \"children\": {children}")}} }""";

    private static string Columns(string left, string right, string id = "cols", string section = "handout") =>
        Block(id, "columns", "{}", section, $$"""{ "left": [ {{left}} ], "right": [ {{right}} ] }""");

    private static (Hunt Hunt, Scene Scene) HuntWithScene()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        return (hunt, hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0));
    }

    private static void Save(Plan plan, Scene scene, params string[] blocks) =>
        plan.SetSceneSetupBlocks(scene.Id, J($"[ {string.Join(", ", blocks)} ]"), T0);

    private static RuleParseException Refused(params string[] blocks)
    {
        var (hunt, scene) = HuntWithScene();
        return Assert.Throws<RuleParseException>(() => Save(hunt, scene, blocks));
    }

    // ---- What is accepted ----

    [Fact]
    public void Text_beside_a_chess_board_is_accepted_and_the_blocks_inside_are_found()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Columns(Block("hint", "text", Text), Block("board", "chess-diagram", Board)));

        var columns = Assert.Single(scene.SetupBlocks);
        Assert.Equal(["cols", "hint", "board"], scene.SetupBlocks.Flatten().Select(b => b.Id));
        Assert.Equal(["hint"], columns.Children["left"].Select(b => b.Id));
        Assert.Equal(["board"], columns.Children["right"].Select(b => b.Id));
        Assert.All(columns.Children.Values.SelectMany(a => a), b => Assert.Equal("handout", b.Section));
    }

    [Fact]
    public void An_area_may_be_left_out_or_empty()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block("cols", "columns", "{}", children: """{ "left": [ ] }"""), Block("bare", "columns", "{}"));

        Assert.Equal(2, scene.SetupBlocks.Count);
    }

    [Fact]
    public void The_blocks_inside_survive_a_save_and_load_unchanged()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Columns(Block("hint", "text", Text), Block("board", "chess-diagram", Board)));

        var json = SetupBlockParser.ToJson(scene.SetupBlocks);

        Assert.Equal(["cols", "hint", "board"], SetupBlockParser.Parse(json).Flatten().Select(b => b.Id));
    }

    // ---- What is refused ----

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void Columns_are_a_handout_and_belong_nowhere_else(string section) =>
        Assert.EndsWith(".section", Refused(Block("cols", "columns", "{}", section)).Path);

    [Fact]
    public void Columns_do_not_nest()
    {
        var e = Refused(Columns(Columns(Block("hint", "text", Text), Block("x", "text", Text), id: "inner"), Block("y", "text", Text)));

        Assert.EndsWith(".type", e.Path);
    }

    [Fact]
    public void A_block_inside_columns_is_in_the_same_section()
    {
        var e = Refused(Columns(Block("hint", "text", Text, section: "setup"), Block("board", "chess-diagram", Board)));

        Assert.EndsWith(".section", e.Path);
    }

    [Fact]
    public void An_unknown_area_is_refused()
    {
        var e = Refused(Block("cols", "columns", "{}", children: """{ "middle": [] }"""));

        Assert.EndsWith(".middle", e.Path);
    }

    [Theory]
    [InlineData("text", Text)]
    [InlineData("chess-diagram", Board)]
    public void Only_columns_hold_other_blocks(string type, string config)
    {
        var e = Refused(Block("a", type, config, children: $$"""{ "left": [ {{Block("b", "text", Text)}} ] }"""));

        Assert.EndsWith(".children", e.Path);
    }

    [Fact]
    public void An_id_is_unique_across_the_whole_scene_inside_columns_too()
    {
        var e = Refused(Block("hint", "text", Text), Columns(Block("hint", "text", Text), Block("board", "chess-diagram", Board)));

        Assert.Equal("rules.duplicate-id", e.Code);
        Assert.EndsWith(".id", e.Path);
    }

    [Fact]
    public void The_limit_counts_the_blocks_inside_columns()
    {
        var inside = string.Join(", ", Enumerable.Range(0, SetupBlockParser.MaxBlocksPerScene).Select(i => Block($"t{i}", "text", Text)));

        Assert.Equal("rules.invalid-value", Refused(Columns(inside, "")).Code);
    }

    [Fact]
    public void A_block_inside_columns_is_checked_like_any_other()
    {
        var e = Refused(Columns(Block("board", "chess-diagram", """{ "pieces": [ { "square": "z9", "piece": "wK" } ], "highlights": [] }"""), ""));

        Assert.Contains(".children.left[0].config", e.Path);
    }

    [Fact]
    public void Players_cannot_be_given_a_setup_only_block_through_columns()
    {
        var (hunt, scene) = HuntWithScene();

        // A player's columns block accepts only player blocks: the QR pieces are for the printed sheets.
        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            scene.Id, J("""[ { "id": "c", "type": "columns", "config": {}, "children": { "left": [ { "id": "b", "type": "qr-pieces", "config": {} } ] } } ]"""), T0));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void An_unfinished_block_inside_columns_is_still_to_do()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Columns(Block("hint", "text", Text), Block("board", "chess-diagram", Board)));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("board", scene.Id.ToString(), "pieces"), (issue.Subject, issue.Parameters!["scene"], issue.Parameters["field"]));
    }

    [Fact]
    public void A_cut_qr_code_inside_columns_is_still_checked()
    {
        var (hunt, scene) = HuntWithScene();
        var cut = hunt.AddScene("Skuret", null, SceneMedium.Physical, null, T0);
        var qr = Block("qr", "qr-pieces", $$"""{ "scene": "{{cut.Id}}", "pieces": 4, "parts": [1, 2] }""");
        Save(hunt, scene, Columns(qr, Block("hint", "text", Text)));

        Assert.Contains("qrpieces.part.unobtainable", PlanValidator.Validate(hunt).Select(i => i.Code));
    }

    // ---- Merging ----

    [Fact]
    public void Merging_renames_ids_inside_columns_that_the_target_scene_already_uses()
    {
        var blueprint = Blueprint.Create(Owner, "Skak", null, "da", T0);
        var source = blueprint.AddScene("Brættet", null, SceneMedium.Physical, null, T0);
        Save(blueprint, source, Columns(Block("hint", "text", Text), Block("board", "chess-diagram", Board)));
        var (hunt, target) = HuntWithScene();
        Save(hunt, target, Block("hint", "text", Text), Block("board", "text", Text));

        hunt.MergeIntoScene(target.Id, blueprint, source.Id, T0);

        var ids = target.SetupBlocks.Flatten().Select(b => b.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(["hint", "board", "cols", "hint-2", "board-2"], ids);
        Assert.Equal(["hint-2"], target.SetupBlocks[2].Children["left"].Select(b => b.Id));
    }
}

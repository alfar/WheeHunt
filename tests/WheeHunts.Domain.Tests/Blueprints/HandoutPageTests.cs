using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// A `handout` setup block is one page for the children (more when its content is long): its blocks go one under the other, and
/// two handouts never share a page. It has no title and no settings. A `box` block with the `cut` style is a box with a dashed border and scissors that
/// holds blocks; it sits in a handout or in a column. Both are handout-section only.
/// </summary>
public class HandoutPageTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private const string Text = """{ "text": "Cut out the card." }""";
    private const string Board = """{ "pieces": [], "highlights": [] }""";

    private static string Block(string id, string type, string config, string section = "handout", string? children = null) =>
        $$"""{ "id": "{{id}}", "section": "{{section}}", "type": "{{type}}", "config": {{config}}{{(children is null ? "" : $", \"children\": {children}")}} }""";

    private static string Holder(string type, string id, string inside, string section = "handout", string config = "{}") =>
        Block(id, type, config, section, $$"""{ "default": [ {{inside}} ] }""");

    private static string Handout(string id, string inside, string section = "handout") => Holder("handout", id, inside, section);

    // The player's box block with the `cut` style: the dashed border with scissors.
    private static string CutBox(string id, string inside, string section = "handout") =>
        Holder("box", id, inside, section, """{ "style": "cut" }""");

    private static string Columns(string left, string right, string id = "cols") =>
        Block(id, "columns", "{}", children: $$"""{ "left": [ {{left}} ], "right": [ {{right}} ] }""");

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
    public void A_handout_holds_blocks_in_order_and_they_survive_a_save_and_load()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Handout("page", $"{Block("title", "text", Text)}, {Block("board", "chess-diagram", Board)}"));

        var page = Assert.Single(scene.SetupBlocks);
        Assert.Equal(["title", "board"], page.Children["default"].Select(b => b.Id));
        Assert.All(page.Children["default"], b => Assert.Equal("handout", b.Section));
        Assert.Equal(["page", "title", "board"], SetupBlockParser.Parse(SetupBlockParser.ToJson(scene.SetupBlocks)).Flatten().Select(b => b.Id));
    }

    [Fact]
    public void Two_handouts_are_two_blocks_so_they_are_two_pages()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Handout("one", Block("a", "text", Text)), Handout("two", Block("b", "text", Text)));

        Assert.Equal(["one", "two"], scene.SetupBlocks.Select(b => b.Id));
    }

    [Fact]
    public void A_cut_box_may_sit_in_a_handout_or_in_a_column_and_hold_columns()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Handout(
            "page",
            $"{CutBox("card", Block("a", "text", Text))}, {Columns(CutBox("left-card", Block("b", "text", Text)), Block("c", "text", Text))}, "
            + CutBox("wide", Columns(Block("d", "text", Text), Block("e", "text", Text), "inner"))));

        Assert.Equal(["page", "card", "a", "cols", "left-card", "b", "c", "wide", "inner", "d", "e"], scene.SetupBlocks.Flatten().Select(b => b.Id));
    }

    [Fact]
    public void A_handout_may_be_empty_and_a_handout_with_no_children_property_is_accepted()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Handout("page", ""), Block("bare", "handout", "{}"), Block("bare-box", "box", """{ "style": "cut" }"""));

        Assert.Equal(3, scene.SetupBlocks.Count);
    }

    [Fact]
    public void A_block_loose_in_the_handout_section_is_still_accepted()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block("board", "chess-diagram", Board), Handout("page", Block("a", "text", Text)));

        Assert.Equal(2, scene.SetupBlocks.Count);
    }

    // ---- What is refused ----

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void Handouts_and_boxes_belong_in_the_handout_section_only(string section)
    {
        Assert.EndsWith(".section", Refused(Handout("x", "", section)).Path);
        Assert.EndsWith(".section", Refused(CutBox("y", "", section)).Path);
    }

    [Fact]
    public void An_unknown_box_style_is_refused()
    {
        Assert.EndsWith(".style", Refused(Handout("page", Holder("box", "b", "", config: """{ "style": "dotted" }"""))).Path);
    }

    [Fact]
    public void A_handout_is_never_inside_another_block()
    {
        Assert.EndsWith(".type", Refused(Handout("outer", Handout("inner", ""))).Path);
        Assert.EndsWith(".type", Refused(Handout("page", CutBox("card", Handout("inner", "")))).Path);
        Assert.EndsWith(".type", Refused(Handout("page", Columns(Handout("inner", ""), ""))).Path);
    }

    [Fact]
    public void A_cut_box_does_not_nest_not_even_through_columns()
    {
        Assert.EndsWith(".type", Refused(Handout("page", CutBox("outer", CutBox("inner", "")))).Path);
        Assert.EndsWith(".type", Refused(Handout("page", CutBox("outer", Columns(CutBox("inner", ""), "")))).Path);
    }

    [Fact]
    public void Columns_do_not_nest_even_through_a_cut_box()
    {
        Assert.EndsWith(".type", Refused(Handout("page", Columns(CutBox("card", Columns("", "", "inner")), ""))).Path);
    }

    [Fact]
    public void A_block_inside_a_handout_is_in_the_same_section()
    {
        Assert.EndsWith(".section", Refused(Handout("page", Block("a", "text", Text, section: "setup"))).Path);
    }

    [Fact]
    public void A_handout_has_no_settings_so_a_title_is_refused()
    {
        var e = Refused(Block("page", "handout", """{ "title": "Morse" }"""));

        Assert.Contains(".config", e.Path);
    }

    [Fact]
    public void An_unknown_area_is_refused_in_a_handout()
    {
        Assert.EndsWith(".left", Refused(Block("page", "handout", "{}", children: """{ "left": [] }""")).Path);
    }

    [Fact]
    public void An_id_is_unique_across_the_scene_inside_a_handout_too()
    {
        var e = Refused(Block("a", "text", Text), Handout("page", Block("a", "text", Text)));

        Assert.Equal("rules.duplicate-id", e.Code);
    }

    [Fact]
    public void The_limit_counts_the_blocks_inside_a_handout()
    {
        var inside = string.Join(", ", Enumerable.Range(0, SetupBlockParser.MaxBlocksPerScene).Select(i => Block($"t{i}", "text", Text)));

        Assert.Equal("rules.invalid-value", Refused(Handout("page", inside)).Code);
    }

    [Fact]
    public void Players_cannot_be_given_a_handout()
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(scene.Id, J("""[ { "id": "h", "type": "handout", "config": {} } ]"""), T0));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void An_unfinished_block_inside_a_cut_box_inside_a_handout_is_still_to_do()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Handout("page", CutBox("card", Block("board", "chess-diagram", Board))));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("board", "pieces"), (issue.Subject, issue.Parameters!["field"]));
    }

    // ---- Merging ----

    [Fact]
    public void Merging_renames_ids_inside_a_handout_that_the_target_scene_already_uses()
    {
        var blueprint = Blueprint.Create(Owner, "Skak", null, "da", T0);
        var source = blueprint.AddScene("Brættet", null, SceneMedium.Physical, null, T0);
        Save(blueprint, source, Handout("page", CutBox("card", Block("hint", "text", Text))));
        var (hunt, target) = HuntWithScene();
        Save(hunt, target, Handout("page", Block("hint", "text", Text)));

        hunt.MergeIntoScene(target.Id, blueprint, source.Id, T0);

        var ids = target.SetupBlocks.Flatten().Select(b => b.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(2, target.SetupBlocks.Count);
    }
}

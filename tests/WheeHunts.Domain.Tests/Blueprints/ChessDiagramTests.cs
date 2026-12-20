using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `chess-diagram` handout block: pieces and highlighted squares on an 8 x 8 board. The position needs no legal game;
/// with the limit on, a side may not hold more than it starts with. An empty board is to do on a hunt only.
/// </summary>
public class ChessDiagramTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Block(string pieces, string highlights = "[]", string flags = "", string section = "handout") =>
        $$"""{ "id": "board", "section": "{{section}}", "type": "chess-diagram", "config": { "pieces": {{pieces}}, "highlights": {{highlights}}{{flags}} } }""";

    private static string P(string square, string piece) => $$"""{ "square": "{{square}}", "piece": "{{piece}}" }""";

    private static (Hunt Hunt, Scene Scene) HuntWithScene()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        return (hunt, hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0));
    }

    private static void SetSetup(Plan plan, Scene scene, string block) =>
        plan.SetSceneSetupBlocks(scene.Id, J($"[ {block} ]"), T0);

    // ---- What is accepted ----

    [Fact]
    public void Any_position_is_accepted_even_an_illegal_one()
    {
        var (hunt, scene) = HuntWithScene();

        SetSetup(hunt, scene, Block($"[ {P("a1", "wK")}, {P("a2", "wK")}, {P("h8", "bP")} ]", """["d3", "e4"]"""));

        Assert.Equal("chess-diagram", Assert.Single(scene.SetupBlocks).Type);
    }

    [Fact]
    public void A_full_starting_set_passes_the_limit()
    {
        var (hunt, scene) = HuntWithScene();
        var pawns = string.Join(", ", "abcdefgh".Select(f => P($"{f}2", "wP")));

        SetSetup(hunt, scene, Block($"[ {P("e1", "wK")}, {P("d1", "wQ")}, {P("a1", "wR")}, {P("h1", "wR")}, {pawns} ]", flags: ", \"limit\": true"));

        Assert.Single(scene.SetupBlocks);
    }

    // ---- What is refused ----

    [Theory]
    [InlineData("i1", "wK")]
    [InlineData("a9", "wK")]
    [InlineData("a0", "wK")]
    [InlineData("A1", "wK")]
    [InlineData("a", "wK")]
    [InlineData("a1", "xK")]
    [InlineData("a1", "wX")]
    [InlineData("a1", "K")]
    [InlineData("a1", "wKK")]
    public void A_piece_needs_a_real_square_and_a_real_piece(string square, string piece)
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block($"[ {P(square, piece)} ]")));
    }

    [Fact]
    public void Two_pieces_cannot_share_a_square()
    {
        var (hunt, scene) = HuntWithScene();

        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block($"[ {P("e4", "wK")}, {P("e4", "bK")} ]")));

        Assert.EndsWith(".square", e.Path);
    }

    [Theory]
    [InlineData("""["z9"]""")]
    [InlineData("""["e4", "e4"]""")]
    [InlineData("[4]")]
    public void A_highlight_is_a_real_square_listed_once(string highlights)
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block("[]", highlights)));
    }

    [Fact]
    public void The_limit_refuses_a_second_king_but_only_while_it_is_on()
    {
        var (hunt, scene) = HuntWithScene();
        var twoKings = $"[ {P("a1", "wK")}, {P("a2", "wK")} ]";

        SetSetup(hunt, scene, Block(twoKings, flags: ", \"limit\": false"));
        SetSetup(hunt, scene, Block(twoKings));
        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block(twoKings, flags: ", \"limit\": true")));

        Assert.EndsWith(".piece", e.Path);
    }

    [Fact]
    public void The_limit_counts_each_colour_on_its_own()
    {
        var (hunt, scene) = HuntWithScene();

        SetSetup(hunt, scene, Block($"[ {P("a1", "wK")}, {P("a8", "bK")} ]", flags: ", \"limit\": true"));
        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block($"[ {P("a1", "wK")}, {P("a8", "wK")} ]", flags: ", \"limit\": true")));
    }

    [Fact]
    public void The_limit_allows_eight_pawns_but_not_nine()
    {
        var (hunt, scene) = HuntWithScene();
        var eight = "abcdefgh".Select(f => P($"{f}3", "bP")).ToList();

        SetSetup(hunt, scene, Block($"[ {string.Join(", ", eight)} ]", flags: ", \"limit\": true"));
        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block($"[ {string.Join(", ", eight.Append(P("a4", "bP")))} ]", flags: ", \"limit\": true")));
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("h8")]
    public void The_limit_keeps_pawns_off_the_first_and_last_rank(string square)
    {
        var (hunt, scene) = HuntWithScene();

        SetSetup(hunt, scene, Block($"[ {P(square, "wP")} ]"));
        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block($"[ {P(square, "wP")} ]", flags: ", \"limit\": true")));
    }

    [Theory]
    [InlineData(", \"limit\": \"yes\"")]
    [InlineData(", \"coordinates\": 1")]
    [InlineData(", \"colour\": \"red\"")]
    public void The_flags_are_booleans_and_unknown_properties_are_refused(string flags)
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block("[]", flags: flags)));
    }

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void The_diagram_is_a_handout_and_belongs_nowhere_else(string section)
    {
        var (hunt, scene) = HuntWithScene();

        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, scene, Block("[]", section: section)));

        Assert.EndsWith(".section", e.Path);
    }

    [Fact]
    public void A_virtual_scene_may_hold_the_diagram_as_a_hint_and_its_config_is_checked_as_on_a_handout()
    {
        var (hunt, scene) = HuntWithScene();

        hunt.SetSceneBlocks(scene.Id, J("""[ { "id": "board", "type": "chess-diagram", "config": { "pieces": [], "highlights": [] } } ]"""), T0);

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            scene.Id, J("""[ { "id": "board", "type": "chess-diagram", "config": { "pieces": [ { "square": "z9", "piece": "wK" } ], "highlights": [] } } ]"""), T0));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void A_hunt_lists_an_empty_board_as_to_do_but_a_blueprint_does_not()
    {
        var (hunt, scene) = HuntWithScene();
        SetSetup(hunt, scene, Block("[]"));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("board", scene.Id.ToString(), "pieces"), (issue.Subject, issue.Parameters!["scene"], issue.Parameters["field"]));
        Assert.True(PlanValidator.IsUnfinished(hunt));

        var blueprint = Blueprint.Create(Owner, "Skak", null, "da", T0);
        var bpScene = blueprint.AddScene("Brættet", null, SceneMedium.Physical, null, T0);
        SetSetup(blueprint, bpScene, Block("[]"));
        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Theory]
    [InlineData("[]", """["d3"]""")]
    [InlineData("""[ { "square": "e4", "piece": "wK" } ]""", "[]")]
    public void A_board_with_a_piece_or_a_highlight_is_finished(string pieces, string highlights)
    {
        var (hunt, scene) = HuntWithScene();
        SetSetup(hunt, scene, Block(pieces, highlights));

        Assert.DoesNotContain("hunt.field.missing", PlanValidator.Validate(hunt).Select(i => i.Code));
    }
}

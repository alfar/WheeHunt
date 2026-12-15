using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `qr-pieces` handout block: a scene's QR code cut into pieces, some of which a handout hands out. The config is
/// checked when it is saved; what is still empty is to-do on a hunt, and a piece nobody hands out is reported for a hunt only.
/// </summary>
public class QrPiecesTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Block(string id, string scene, int pieces, string parts, string section = "handout") =>
        $$"""{ "id": "{{id}}", "section": "{{section}}", "type": "qr-pieces", "config": { "scene": "{{scene}}", "pieces": {{pieces}}, "parts": {{parts}} } }""";

    private static (Hunt Hunt, Scene Gate, Scene Shed) HuntWithTwoScenes()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var gate = hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0);
        var shed = hunt.AddScene("Skuret", null, SceneMedium.Physical, null, T0);
        return (hunt, gate, shed);
    }

    private static void SetSetup(Plan plan, Scene scene, params string[] blocks) =>
        plan.SetSceneSetupBlocks(scene.Id, J($"[ {string.Join(", ", blocks)} ]"), T0);

    private static string[] Codes(Plan p) => PlanValidator.Validate(p).Select(i => i.Code).ToArray();

    // ---- What is accepted ----

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    public void A_code_can_be_cut_into_four_six_or_nine_pieces(int pieces)
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();

        SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), pieces, "[1, 2]"));

        Assert.Equal("qr-pieces", Assert.Single(shed.SetupBlocks).Type);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    [InlineData(16)]
    public void Other_numbers_of_pieces_are_refused(int pieces)
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();

        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), pieces, "[]")));

        Assert.EndsWith(".pieces", e.Path);
    }

    [Theory]
    [InlineData("[0]")]
    [InlineData("[5]")]
    [InlineData("[1, 1]")]
    [InlineData("[\"1\"]")]
    public void A_part_must_be_a_piece_of_the_code_and_listed_once(string parts)
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();

        Assert.Throws<RuleParseException>(() => SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), 4, parts)));
    }

    [Fact]
    public void The_scene_is_an_id_or_empty_and_nothing_else()
    {
        var (hunt, _, shed) = HuntWithTwoScenes();

        SetSetup(hunt, shed, Block("cut", "", 4, "[]"));
        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, shed, Block("cut", "the gate", 4, "[]")));

        Assert.EndsWith(".scene", e.Path);
    }

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void The_pieces_are_a_handout_and_belong_nowhere_else(string section)
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();

        var e = Assert.Throws<RuleParseException>(() => SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), 4, "[1]", section)));

        Assert.EndsWith(".section", e.Path);
    }

    [Fact]
    public void Players_cannot_be_given_the_pieces()
    {
        var (hunt, gate, _) = HuntWithTwoScenes();

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            gate.Id, J($$"""[ { "id": "cut", "type": "qr-pieces", "config": { "scene": "", "pieces": 4, "parts": [] } } ]"""), T0));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void A_hunt_lists_an_empty_scene_and_no_parts_as_to_do_but_a_blueprint_does_not()
    {
        var (hunt, _, shed) = HuntWithTwoScenes();
        SetSetup(hunt, shed, Block("cut", "", 4, "[]"));

        var issues = PlanValidator.Validate(hunt).Where(i => i.Code == "hunt.field.missing").ToList();

        Assert.Equal(["scene", "parts"], issues.Select(i => i.Parameters!["field"]));
        Assert.All(issues, i => Assert.Equal(("cut", shed.Id.ToString()), (i.Subject, i.Parameters!["scene"])));
        Assert.True(PlanValidator.IsUnfinished(hunt));

        var blueprint = Blueprint.Create(Owner, "Dele", null, "da", T0);
        var scene = blueprint.AddScene("Skuret", null, SceneMedium.Physical, null, T0);
        SetSetup(blueprint, scene, Block("cut", "", 4, "[]"));
        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Fact]
    public void A_scene_that_is_gone_counts_as_not_chosen()
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();
        SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), 4, "[1, 2, 3, 4]"));
        Assert.DoesNotContain("hunt.field.missing", Codes(hunt));

        hunt.RemoveScene(gate.Id, T0);

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");
        Assert.Equal("scene", issue.Parameters!["field"]);
    }

    // ---- Every piece has to be handed out somewhere ----

    [Fact]
    public void A_hunt_that_hands_out_every_piece_has_nothing_to_report()
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();
        var other = hunt.AddScene("Kælderen", null, SceneMedium.Physical, null, T0);
        SetSetup(hunt, shed, Block("a", gate.Id.ToString(), 4, "[1, 2]"));
        SetSetup(hunt, other, Block("b", gate.Id.ToString(), 4, "[3, 4]"));

        Assert.DoesNotContain(Codes(hunt), c => c.StartsWith("qrpieces.", StringComparison.Ordinal));
    }

    [Fact]
    public void A_piece_that_nothing_hands_out_is_reported_for_the_scene_whose_code_it_is()
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();
        SetSetup(hunt, shed, Block("a", gate.Id.ToString(), 6, "[1, 2, 4]"));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "qrpieces.part.unobtainable");

        Assert.Equal(gate.Id.ToString(), issue.Subject);
        Assert.Equal("3, 5, 6", issue.Parameters!["parts"]);
    }

    [Fact]
    public void Pieces_of_different_cuts_of_one_code_cannot_be_put_together()
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();
        SetSetup(hunt, shed, Block("a", gate.Id.ToString(), 4, "[1, 2]"), Block("b", gate.Id.ToString(), 9, "[3]"));

        var codes = Codes(hunt);

        Assert.Contains("qrpieces.pieces.differ", codes);
        Assert.DoesNotContain("qrpieces.part.unobtainable", codes);
    }

    [Fact]
    public void A_blueprint_is_never_checked_for_handed_out_pieces()
    {
        var blueprint = Blueprint.Create(Owner, "Dele", null, "da", T0);
        var gate = blueprint.AddScene("Porten", null, SceneMedium.Physical, null, T0);
        var shed = blueprint.AddScene("Skuret", null, SceneMedium.Physical, null, T0);
        SetSetup(blueprint, shed, Block("a", gate.Id.ToString(), 4, "[1]"));

        Assert.DoesNotContain(Codes(blueprint), c => c.StartsWith("qrpieces.", StringComparison.Ordinal));
    }

    // ---- Moving between plans ----

    private static (Hunt Hunt, Scene Gate, Scene Shed) HuntWithHandout()
    {
        var (hunt, gate, shed) = HuntWithTwoScenes();
        SetSetup(hunt, shed, Block("cut", gate.Id.ToString(), 4, "[1, 3]"));
        return (hunt, gate, shed);
    }

    private static string SceneOfCut(Scene scene) => QrPieces.Read(scene.SetupBlocks.Single(b => b.Type == QrPieces.Type).Config).Scene?.ToString() ?? "";

    [Fact]
    public void Lifting_both_scenes_keeps_the_pointer_and_follows_the_new_scene_ids()
    {
        var (hunt, gate, shed) = HuntWithHandout();

        var blueprint = PlanFragments.Select(hunt, [gate.Id, shed.Id]).ToBlueprint("Dele", null, new HashSet<Guid>(), T0).Blueprint;

        var newGate = blueprint.Scenes.Single(s => s.Title == "Porten");
        var newShed = blueprint.Scenes.Single(s => s.Title == "Skuret");
        Assert.Equal(newGate.Id.ToString(), SceneOfCut(newShed));
        Assert.Equal([1, 3], QrPieces.Read(newShed.SetupBlocks.Single().Config).Parts);
    }

    [Fact]
    public void Lifting_only_the_handout_leaves_the_scene_empty_to_choose_again()
    {
        var (hunt, _, shed) = HuntWithHandout();

        var blueprint = PlanFragments.Select(hunt, [shed.Id]).ToBlueprint("Dele", null, new HashSet<Guid>(), T0).Blueprint;

        var block = blueprint.Scenes.Single().SetupBlocks.Single();
        Assert.Null(QrPieces.Read(block.Config).Scene);
        Assert.Equal([1, 3], QrPieces.Read(block.Config).Parts);
    }

    [Fact]
    public void Adding_a_blueprint_twice_points_each_copy_at_its_own_scene()
    {
        var (source, gate, shed) = HuntWithHandout();
        var blueprint = PlanFragments.Select(source, [gate.Id, shed.Id]).ToBlueprint("Dele", null, new HashSet<Guid>(), T0).Blueprint;
        var target = Hunt.Create(Owner, "Ny", null, "da", T0);

        target.AddFragment(blueprint, T0);
        target.AddFragment(blueprint, T0);

        var gates = target.Scenes.Where(s => s.Title == "Porten").Select(s => s.Id.ToString()).ToList();
        var cuts = target.Scenes.Where(s => s.Title == "Skuret").Select(SceneOfCut).ToList();
        Assert.Equal(gates, cuts);
        Assert.Equal(2, gates.Distinct().Count());
    }

    [Fact]
    public void Merging_a_handout_scene_into_another_scene_brings_the_block_along()
    {
        var (source, gate, shed) = HuntWithHandout();
        var blueprint = PlanFragments.Select(source, [gate.Id, shed.Id]).ToBlueprint("Dele", null, new HashSet<Guid>(), T0).Blueprint;
        var target = Hunt.Create(Owner, "Ny", null, "da", T0);
        var scene = target.AddScene("Her", null, SceneMedium.Physical, null, T0);

        target.MergeIntoScene(scene.Id, blueprint, blueprint.Scenes.Single(s => s.Title == "Skuret").Id, T0);

        // The code it cuts was in another scene of the blueprint, which did not come along: it is empty, to choose again.
        var block = scene.SetupBlocks.Single();
        Assert.Equal("qr-pieces", block.Type);
        Assert.Null(QrPieces.Read(block.Config).Scene);
        Assert.Equal([1, 3], QrPieces.Read(block.Config).Parts);
    }
}

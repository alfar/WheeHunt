using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `wire-manual` handout block: one entry of a manual for a `wire-cut` puzzle, with the same config (the wires, and the order
/// to cut them in). It is checked when saved; an entry with no wire to cut is to do on a hunt only, and it is never a player block.
/// </summary>
public class WireManualTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Block(string wires = """["red", "blue", "yellow"]""", string order = "[2, 0]", string section = "handout", string extra = "") =>
        $$"""{ "id": "manual", "section": "{{section}}", "type": "wire-manual", "config": { "wires": {{wires}}, "cutOrder": {{order}}{{extra}} } }""";

    private static (Hunt Hunt, Scene Scene) HuntWithScene()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        return (hunt, hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0));
    }

    private static void Save(Plan plan, Scene scene, string block) => plan.SetSceneSetupBlocks(scene.Id, J($"[ {block} ]"), T0);

    private static RuleParseException Refused(string block)
    {
        var (hunt, scene) = HuntWithScene();
        return Assert.Throws<RuleParseException>(() => Save(hunt, scene, block));
    }

    [Theory]
    [InlineData("""["red", "blue"]""", "[1, 0]")]
    [InlineData("""["red", "red", "white", "black"]""", "[3]")]
    [InlineData("""["red", "blue", "yellow", "green", "black", "white", "red", "blue"]""", "[7, 6, 5, 4, 3, 2, 1, 0]")]
    public void Wires_and_a_cut_order_are_accepted(string wires, string order)
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block(wires, order));

        Assert.Equal("wire-manual", Assert.Single(scene.SetupBlocks).Type);
    }

    [Theory]
    [InlineData("""["red"]""", "[0]")]
    [InlineData("""["red", "blue", "yellow", "green", "black", "white", "red", "blue", "red"]""", "[0]")]
    [InlineData("""["red", "pink"]""", "[0]")]
    [InlineData("""["red", 5]""", "[0]")]
    public void The_wires_are_two_to_eight_known_colours(string wires, string order) =>
        Assert.Contains(".wires", Refused(Block(wires, order)).Path);

    [Theory]
    [InlineData("[0, 0]")]
    [InlineData("[3]")]
    [InlineData("[-1]")]
    [InlineData("""["a"]""")]
    [InlineData("[0, 1, 0]")]
    [InlineData("[0, 1, 2, 0]")]
    public void The_order_names_each_wire_of_the_manual_at_most_once(string order) =>
        Assert.Contains(".cutOrder", Refused(Block(order: order)).Path);

    [Fact]
    public void Unknown_properties_are_refused() => Refused(Block(extra: ", \"prompt\": \"Cut\""));

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void The_manual_is_a_handout_and_belongs_nowhere_else(string section) =>
        Assert.EndsWith(".section", Refused(Block(section: section)).Path);

    [Fact]
    public void Players_cannot_be_given_the_manual()
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            scene.Id, J("""[ { "id": "manual", "type": "wire-manual", "config": { "wires": ["red", "blue"], "cutOrder": [0] } } ]"""), T0));
    }

    [Fact]
    public void A_hunt_lists_an_entry_with_nothing_to_cut_as_to_do_but_a_blueprint_does_not()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block(order: "[]"));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("manual", "cutOrder"), (issue.Subject, issue.Parameters!["field"]));

        var blueprint = Blueprint.Create(Owner, "Manual", null, "da", T0);
        var bpScene = blueprint.AddScene("Brevet", null, SceneMedium.Physical, null, T0);
        Save(blueprint, bpScene, Block(order: "[]"));
        Assert.Empty(PlanValidator.Validate(blueprint));
    }
}

using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `coordinate-grid` handout block: hints in a grid addressed like battleship squares (D3), optionally chained so one
/// hint names the next square. The config is checked when it is saved; a grid with nothing in it is to do on a hunt only.
/// </summary>
public class CoordinateGridTests
{
    private static readonly Guid Photo = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Block(string cells, int columns = 8, int rows = 8, string chain = "[]", string extra = "", string section = "handout") =>
        $$"""{ "id": "grid", "section": "{{section}}", "type": "coordinate-grid", "config": { "columns": {{columns}}, "rows": {{rows}}, "cells": {{cells}}, "chain": {{chain}}{{extra}} } }""";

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

    // ---- What is accepted ----

    [Fact]
    public void A_grid_of_texts_and_pictures_with_a_chain_is_accepted()
    {
        var (hunt, scene) = HuntWithScene();
        var cells = $$"""
            { "D3": { "text": "Under the stairs" },
              "B7": { "image": { "kind": "asset", "mediaId": "{{Photo}}" } },
              "H8": { "text": "The shed", "image": { "kind": "none" } } }
            """;

        Save(hunt, scene, Block(cells, chain: """["D3", "B7", "H8"]"""));

        Assert.Equal("coordinate-grid", Assert.Single(scene.SetupBlocks).Type);
    }

    [Theory]
    [InlineData(1, 1, "A1")]
    [InlineData(10, 10, "J10")]
    [InlineData(8, 8, "H8")]
    public void The_corners_of_the_grid_are_squares(int columns, int rows, string square)
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block($$"""{ "{{square}}": { "text": "x" } }""", columns, rows, $"[\"{square}\"]"));

        Assert.Single(scene.SetupBlocks);
    }

    [Fact]
    public void A_square_may_be_left_without_a_hint_as_a_decoy()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block("""{ "A1": { "text": "x" }, "A2": {} }"""));

        Assert.Single(scene.SetupBlocks);
    }

    // ---- What is refused ----

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public void The_size_is_one_to_ten(int size)
    {
        Assert.EndsWith(".columns", Refused(Block("{}", columns: size)).Path);
        Assert.EndsWith(".rows", Refused(Block("{}", rows: size)).Path);
    }

    [Theory]
    [InlineData("I9", 8, 8)]
    [InlineData("A9", 8, 8)]
    [InlineData("A0", 8, 8)]
    [InlineData("a1", 8, 8)]
    [InlineData("K1", 10, 10)]
    [InlineData("A11", 10, 10)]
    [InlineData("1A", 8, 8)]
    [InlineData("AA1", 8, 8)]
    [InlineData("D3 ", 8, 8)]
    public void A_cell_must_be_a_square_inside_the_grid(string square, int columns, int rows) =>
        Assert.Contains(".cells.", Refused(Block($$"""{ "{{square}}": { "text": "x" } }""", columns, rows)).Path);

    [Fact]
    public void The_text_of_a_cell_is_short_and_not_empty()
    {
        Assert.EndsWith(".text", Refused(Block($$"""{ "A1": { "text": "{{new string('x', CoordinateGrid.MaxText + 1)}}" } }""")).Path);
        Assert.EndsWith(".text", Refused(Block("""{ "A1": { "text": "" } }""")).Path);
        Assert.EndsWith(".text", Refused(Block("""{ "A1": { "text": 5 } }""")).Path);
    }

    [Theory]
    [InlineData("""{ "kind": "photo" }""")]
    [InlineData("""{ "kind": "asset" }""")]
    [InlineData("""{ "kind": "asset", "mediaId": "not-a-guid" }""")]
    [InlineData("""{ "kind": "url", "url": "javascript:alert(1)" }""")]
    [InlineData("\"https://example.com/a.png\"")]
    public void A_picture_must_be_a_valid_media_reference(string image) =>
        Assert.Contains(".cells.A1.image", Refused(Block($$"""{ "A1": { "image": {{image}} } }""")).Path);

    [Fact]
    public void A_cell_has_nothing_but_text_and_image()
    {
        var e = Refused(Block("""{ "A1": { "text": "x", "link": "https://example.com" } }"""));

        Assert.Contains(".cells.A1", e.Path);
    }

    [Theory]
    [InlineData("""["D3", "D3"]""", "rules.duplicate-id")]
    [InlineData("""["I1"]""", "rules.invalid-value")]
    [InlineData("""[3]""", "rules.invalid-value")]
    [InlineData("""["d3"]""", "rules.invalid-value")]
    public void The_chain_is_squares_of_the_grid_listed_once(string chain, string code)
    {
        var e = Refused(Block("""{ "D3": { "text": "x" } }""", chain: chain));

        Assert.Equal(code, e.Code);
        Assert.Contains(".chain[", e.Path);
    }

    [Fact]
    public void Shrinking_the_grid_under_a_filled_square_is_refused()
    {
        Assert.Contains(".cells.", Refused(Block("""{ "H8": { "text": "x" } }""", columns: 4, rows: 4)).Path);
    }

    [Fact]
    public void Unknown_properties_are_refused() => Refused(Block("{}", extra: ", \"title\": \"Grid\""));

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void The_grid_is_a_handout_and_belongs_nowhere_else(string section) =>
        Assert.EndsWith(".section", Refused(Block("{}", section: section)).Path);

    [Fact]
    public void Players_cannot_be_given_the_grid()
    {
        var (hunt, scene) = HuntWithScene();

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            scene.Id, J("""[ { "id": "grid", "type": "coordinate-grid", "config": { "columns": 8, "rows": 8, "cells": {}, "chain": [] } } ]"""), T0));
    }

    // ---- Pictures ----

    [Fact]
    public void A_picture_in_a_square_is_found_as_an_image_of_the_plan()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block($$"""{ "B2": { "text": "Kitchen", "image": { "kind": "asset", "mediaId": "{{Photo}}" } } }"""));

        // The host checks these ids (public for a blueprint, the author's own or public for a hunt) and keeps them alive.
        Assert.Equal([Photo], MediaReferences.In(J(scene.SetupBlocksJson)));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void A_hunt_lists_a_grid_with_no_hints_as_to_do_but_a_blueprint_does_not()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block("""{ "A1": {}, "A2": { "image": { "kind": "none" } } }"""));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("grid", scene.Id.ToString(), "cells"), (issue.Subject, issue.Parameters!["scene"], issue.Parameters["field"]));
        Assert.True(PlanValidator.IsUnfinished(hunt));

        var blueprint = Blueprint.Create(Owner, "Gitter", null, "da", T0);
        var bpScene = blueprint.AddScene("Brevet", null, SceneMedium.Physical, null, T0);
        Save(blueprint, bpScene, Block("{}"));
        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Theory]
    [InlineData("""{ "A1": { "text": "x" } }""")]
    [InlineData("""{ "A1": { "image": { "kind": "url", "url": "https://example.com/a.png" } } }""")]
    public void A_grid_with_one_hint_is_finished(string cells)
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block(cells));

        Assert.DoesNotContain("hunt.field.missing", PlanValidator.Validate(hunt).Select(i => i.Code));
    }
}

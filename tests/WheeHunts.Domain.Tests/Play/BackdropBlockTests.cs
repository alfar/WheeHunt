using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

public class BackdropBlockTests
{
    private const string Url = """{ "kind": "url", "url": "https://e.com/frame.png" }""";

    private static string Cfg(string rest = "") => $$"""{ "image": {{Url}}{{rest}} }""";

    [Fact]
    public void A_backdrop_is_a_display_container_with_one_area()
    {
        var type = PuzzleHelpers.Type("backdrop");
        type.ValidateConfig(J(Cfg()), "$");

        Assert.False(type.Interactive);
        Assert.Equal(["default"], type.Areas);
        Assert.Equal("play.puzzle.not-interactive", PuzzleHelpers.InputError("backdrop", Cfg(), "1"));
    }

    [Fact]
    public void The_view_fills_in_cover_and_a_padding_of_16_when_nothing_is_set()
    {
        var view = PuzzleHelpers.Type("backdrop").View(J(Cfg()), PuzzleHelpers.Fresh);

        Assert.Equal("https://e.com/frame.png", (string?)view["image"]!["url"]);
        Assert.Equal("cover", (string?)view["mode"]);
        Assert.Null(view["slice"]);
        Assert.Equal(16, (int)view["padding"]!["left"]!);
        Assert.Equal(0, (int)view["margin"]!["top"]!);
    }

    [Fact]
    public void A_nine_slice_view_carries_the_slice_and_the_spaces_with_missing_sides_as_zero()
    {
        var config = Cfg("""
            , "mode": "nine-slice", "slice": { "top": 20, "right": 24, "bottom": 20, "left": 24 },
              "padding": { "top": 4, "left": 8 }, "margin": { "bottom": 12 }
            """);
        var type = PuzzleHelpers.Type("backdrop");
        type.ValidateConfig(J(config), "$");

        var view = type.View(J(config), PuzzleHelpers.Fresh);

        Assert.Equal("nine-slice", (string?)view["mode"]);
        Assert.Equal(24, (int)view["slice"]!["right"]!);
        Assert.Equal(4, (int)view["padding"]!["top"]!);
        Assert.Equal(0, (int)view["padding"]!["right"]!); // a side left out is 0 once a padding is given
        Assert.Equal(12, (int)view["margin"]!["bottom"]!);
    }

    [Fact]
    public void An_uploaded_image_is_given_as_its_id_for_the_host_to_turn_into_an_address()
    {
        var id = "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";
        var view = PuzzleHelpers.Type("backdrop").View(J($$"""{ "image": { "kind": "asset", "mediaId": "{{id}}" } }"""), PuzzleHelpers.Fresh);

        Assert.Equal(id, (string?)view["image"]!["mediaId"]);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "url", "url": "https://e.com/a.png" }, "columns": 2, "rows": 2, "index": 0 } }""")] // a cell cannot be a background
    [InlineData("""{ "image": { "kind": "url", "url": "javascript:alert(1)" } }""")]
    [InlineData("""{ "image": { "kind": "url", "url": "//evil.example/a.png" } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "mode": "stretch" }""")]
    [InlineData("""{ "image": { "kind": "none" }, "slice": { "top": 1, "right": 1, "bottom": 1, "left": 1 } }""")] // a slice needs the nine-slice mode
    [InlineData("""{ "image": { "kind": "none" }, "mode": "nine-slice", "slice": { "top": 1, "right": 1, "bottom": 1 } }""")] // all four sides
    [InlineData("""{ "image": { "kind": "none" }, "mode": "nine-slice", "slice": { "top": -1, "right": 1, "bottom": 1, "left": 1 } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "mode": "nine-slice", "slice": { "top": 4001, "right": 1, "bottom": 1, "left": 1 } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "padding": { "top": 201 } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "padding": { "top": 1.5 } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "padding": { "middle": 1 } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "margin": 5 }""")]
    [InlineData("""{ "image": { "kind": "none" }, "margin": { "left": "5" } }""")]
    [InlineData("""{ "image": { "kind": "none" }, "colour": "red" }""")]
    public void Invalid_backdrops_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("backdrop", config));

    [Fact]
    public void A_draft_saves_but_lists_the_empty_image_and_a_nine_slice_without_a_slice()
    {
        var type = PuzzleHelpers.Type("backdrop");
        var draft = J("""{ "image": { "kind": "none" }, "mode": "nine-slice" }""");
        type.ValidateConfig(draft, "$");

        Assert.Equal(["image", "slice"], type.Missing(draft));
        Assert.Empty(type.Missing(J(Cfg())));
        Assert.Null(type.View(draft, PuzzleHelpers.Fresh)["image"]); // nothing to draw yet
    }

    [Fact]
    public void A_backdrop_nests_blocks_by_area_like_a_box()
    {
        var blocks = BlockParser.Parse($$"""
            [ { "id": "frame", "type": "backdrop", "config": {{Cfg()}}, "children": { "default": [
                { "id": "t", "type": "text", "config": { "text": "x" } } ] } } ]
            """);

        Assert.Equal(["frame", "t"], blocks.Flatten().Select(b => b.Id));
    }
}

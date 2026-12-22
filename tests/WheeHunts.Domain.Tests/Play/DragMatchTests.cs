using System.Text.Json;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

public class DragMatchTests
{
    private const string Config = """
        { "prompt": "Match them.", "pairs": [
          { "image": { "kind": "url", "url": "https://e.com/a.png" }, "alt": "A" },
          { "image": { "kind": "url", "url": "https://e.com/b.png" }, "alt": "B", "target": { "kind": "url", "url": "https://e.com/b-place.png" } },
          { "image": { "kind": "url", "url": "https://e.com/c.png" }, "alt": "C" } ] }
        """;

    private static string Drop(int piece, int target) => $$"""{ "piece": {{piece}}, "target": {{target}} }""";

    /// <summary>The area that is right for a piece, found from the view the way a phone never could: the area showing that piece's own picture.</summary>
    private static int AreaOf(int piece, BlockStatus status)
    {
        var view = PuzzleHelpers.Type("drag-match").View(J(Config), status);
        var url = piece == 1 ? "https://e.com/b-place.png" : $"https://e.com/{"abc"[piece]}.png";
        return (int)view["targets"]!.AsArray().Single(t => (string?)t!["image"]!["url"] == url)!["id"]!;
    }

    [Fact]
    public void The_view_has_pieces_and_areas_but_never_says_which_belongs_to_which()
    {
        var type = PuzzleHelpers.Type("drag-match");
        type.ValidateConfig(J(Config), "$");

        var view = type.View(J(Config), PuzzleHelpers.Fresh);

        Assert.True(type.Interactive);
        Assert.Equal("Match them.", (string?)view["prompt"]);
        Assert.Equal(3, view["pieces"]!.AsArray().Count);
        Assert.Equal(3, view["targets"]!.AsArray().Count);
        Assert.All(view["targets"]!.AsArray(), t => Assert.Null(t!["piece"]));
        Assert.DoesNotContain("alt", view["targets"]!.AsArray()[0]!.AsObject().Select(p => p.Key)); // an area has no label of its own
        for (var piece = 0; piece < 3; piece++)
        {
            Assert.NotEqual(piece, AreaOf(piece, PuzzleHelpers.Fresh)); // the numbers do not match, so ids give nothing away
        }
    }

    [Fact]
    public void Dropping_a_piece_on_its_area_places_it_and_the_last_one_solves()
    {
        var status = PuzzleHelpers.Fresh;
        for (var piece = 0; piece < 2; piece++)
        {
            var (result, next) = PuzzleHelpers.Play("drag-match", Config, Drop(piece, AreaOf(piece, status)), status);
            Assert.Equal(AttemptStatus.Progress, result.Status);
            status = next;
        }

        var shown = PuzzleHelpers.Type("drag-match").View(J(Config), status)["targets"]!.AsArray();
        Assert.Equal(2, shown.Count(t => t!["piece"] is not null));

        var (last, _) = PuzzleHelpers.Play("drag-match", Config, Drop(2, AreaOf(2, status)), status);
        Assert.Equal(AttemptStatus.Solved, last.Status);
    }

    [Fact]
    public void A_wrong_area_is_refused_and_stores_nothing()
    {
        var wrong = (AreaOf(0, PuzzleHelpers.Fresh) + 1) % 3;

        var (result, status) = PuzzleHelpers.Play("drag-match", Config, Drop(0, wrong), PuzzleHelpers.Fresh);

        Assert.Equal(AttemptStatus.Wrong, result.Status);
        Assert.Equal("wrong", result.Feedback);
        Assert.Null(result.NewState);
        Assert.Same(PuzzleHelpers.Fresh, status);
    }

    [Fact]
    public void A_placed_piece_dropped_again_changes_nothing()
    {
        var (_, placed) = PuzzleHelpers.Play("drag-match", Config, Drop(0, AreaOf(0, PuzzleHelpers.Fresh)), PuzzleHelpers.Fresh);

        var (again, _) = PuzzleHelpers.Play("drag-match", Config, Drop(0, AreaOf(0, placed)), placed);

        Assert.Equal(AttemptStatus.Progress, again.Status);
        Assert.Equal("already-placed", again.Feedback);
        Assert.Null(again.NewState);
    }

    [Fact]
    public void A_solved_block_shows_every_piece_in_place()
    {
        var view = PuzzleHelpers.Type("drag-match").View(J(Config), new BlockStatus(true, null));

        Assert.All(view["targets"]!.AsArray(), t => Assert.NotNull(t!["piece"]));
    }

    [Theory]
    [InlineData("""{ "piece": 0 }""")]
    [InlineData("""{ "target": 0 }""")]
    [InlineData("""{ "piece": 3, "target": 0 }""")]
    [InlineData("""{ "piece": 0, "target": -1 }""")]
    [InlineData("""{ "piece": "0", "target": 0 }""")]
    [InlineData("""{ "piece": 0, "target": 0, "extra": 1 }""")]
    [InlineData("0")]
    [InlineData("[0, 1]")]
    [InlineData("null")]
    public void Malformed_drops_are_invalid(string input) =>
        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("drag-match", Config, input));

    [Fact]
    public void Stored_state_that_does_not_fit_the_config_counts_as_nothing_placed()
    {
        var bad = new BlockStatus(false, J("""{ "placed": [0, 9] }"""));

        var view = PuzzleHelpers.Type("drag-match").View(J(Config), bad);

        Assert.All(view["targets"]!.AsArray(), t => Assert.Null(t!["piece"]));
    }

    [Theory]
    [InlineData("""{ "pairs": [] }""")]
    [InlineData("""{ "pairs": [ { "image": { "kind": "none" }, "alt": "A" } ] }""")] // one pair is no puzzle
    [InlineData("""{ }""")]
    [InlineData("""{ "pairs": [ { "image": { "kind": "none" } }, { "image": { "kind": "none" }, "alt": "" } ] }""")] // alt is required
    [InlineData("""{ "pairs": [ { "image": { "kind": "url", "url": "javascript:alert(1)" }, "alt": "A" }, { "image": { "kind": "none" }, "alt": "B" } ] }""")]
    [InlineData("""{ "pairs": [ { "image": { "kind": "none" }, "alt": "A", "x": 1 }, { "image": { "kind": "none" }, "alt": "B" } ] }""")]
    [InlineData("""{ "pairs": [ { "image": { "kind": "none" }, "alt": "A", "target": { "kind": "url", "url": "//evil.example/a.png" } }, { "image": { "kind": "none" }, "alt": "B" } ] }""")]
    public void Invalid_configs_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("drag-match", config));

    [Fact]
    public void Too_many_pairs_are_rejected()
    {
        var pair = """{ "image": { "kind": "none" }, "alt": "A" }""";
        var config = $$"""{ "pairs": [ {{string.Join(",", Enumerable.Repeat(pair, 13))}} ] }""";

        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("drag-match", config));
    }

    [Fact]
    public void A_draft_with_empty_pictures_and_descriptions_saves_but_lists_what_is_missing()
    {
        var draft = J("""{ "pairs": [ { "image": { "kind": "none" }, "alt": "" }, { "image": { "kind": "url", "url": "https://e.com/b.png" }, "alt": "B", "target": { "kind": "none" } } ] }""");
        var type = PuzzleHelpers.Type("drag-match");
        type.ValidateConfig(draft, "$");

        Assert.Equal(["pairs[0].image", "pairs[0].alt", "pairs[1].target"], type.Missing(draft));
        Assert.Empty(type.Missing(J(Config)));
    }
}

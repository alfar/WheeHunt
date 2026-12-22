using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>Every puzzle may ask the phone to say "Solved!" (<c>showSolved</c>); by default it does not.</summary>
public class ShowSolvedTests
{
    // Each body is the properties of a valid config; the spaces keep the quotes off the ends of the raw strings.
    public static TheoryData<string, string> Puzzles => new()
    {
        { "code-word", """ "answer": "x" """ },
        { "sequence-memory", """ "pads": 4, "sequence": [0, 1] """ },
        { "wire-cut", """ "wires": ["red", "blue"], "cutOrder": [0, 1] """ },
        { "colour-match", """ "target": "#ff0000" """ },
        { "button", """ "label": "Go" """ },
        { "drag-match", """ "pairs": [ { "image": { "kind": "none" }, "alt": "A" }, { "image": { "kind": "none" }, "alt": "B" } ] """ },
    };

    [Theory]
    [MemberData(nameof(Puzzles))]
    public void The_view_says_whether_to_show_it_and_the_default_is_no(string type, string body)
    {
        var block = PuzzleHelpers.Type(type);
        var plain = J($$"""{ {{body}} }""");
        var asked = J($$"""{ {{body}}, "showSolved": true }""");
        block.ValidateConfig(plain, "$");
        block.ValidateConfig(asked, "$");

        Assert.False((bool)block.View(plain, PuzzleHelpers.Fresh)["showSolved"]!);
        Assert.True((bool)block.View(asked, PuzzleHelpers.Fresh)["showSolved"]!);
        Assert.False((bool)block.View(J($$"""{ {{body}}, "showSolved": false }"""), PuzzleHelpers.Fresh)["showSolved"]!);
    }

    [Theory]
    [MemberData(nameof(Puzzles))]
    public void It_must_be_true_or_false(string type, string body) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError(type, $$"""{ {{body}}, "showSolved": "yes" }"""));
}

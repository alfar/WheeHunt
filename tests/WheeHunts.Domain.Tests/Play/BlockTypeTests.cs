using System.Text.Json;
using WheeHunts.Domain;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

internal static class PuzzleHelpers
{
    public static readonly BlockStatus Fresh = new(false, null);

    public static IBlockType Type(string id) => BlockTypes.Find(id)!;

    public static string ConfigError(string type, string config) =>
        Assert.Throws<RuleParseException>(() => Type(type).ValidateConfig(J(config), "$")).Code;

    public static string InputError(string type, string config, string input, BlockStatus? status = null) =>
        Assert.Throws<DomainException>(() => Type(type).Attempt(J(config), J(input), status ?? Fresh)).Code;

    /// <summary>Plays an attempt and carries the stored state forward, as the Session does.</summary>
    public static (AttemptResult Result, BlockStatus Status) Play(string type, string config, string input, BlockStatus status)
    {
        var result = Type(type).Attempt(J(config), J(input), status);
        return (result, result.NewState is { } s ? new BlockStatus(false, s) : status);
    }
}

public class HintCardTests
{
    [Fact]
    public void A_hint_card_shows_text_and_an_optional_image_and_is_not_interactive()
    {
        var type = PuzzleHelpers.Type("hint-card");
        var config = J("""{ "title": "Clue", "text": "Look under the red pot.", "image": { "kind": "url", "url": "https://example.com/pot.png" }, "imageAlt": "A red pot" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.False(type.Interactive);
        Assert.Equal("Look under the red pot.", (string?)view["text"]);
        Assert.Equal("https://example.com/pot.png", (string?)view["image"]!["url"]);
        Assert.Equal("A red pot", (string?)view["imageAlt"]);
        Assert.Null(type.View(J("""{ "text": "x" }"""), PuzzleHelpers.Fresh)["image"]);
        Assert.Equal("play.puzzle.not-interactive", PuzzleHelpers.InputError("hint-card", """{ "text": "x" }""", "\"x\""));
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "text": "x", "image": { "kind": "url", "url": "https://e.com/a.png" } }""")] // alt text is required with an image
    [InlineData("""{ "text": "x", "imageAlt": "orphan" }""")]
    [InlineData("""{ "text": "x", "image": { "kind": "url", "url": "javascript:alert(1)" }, "imageAlt": "a" }""")]
    [InlineData("""{ "text": "x", "image": { "kind": "url", "url": "//evil.example/a.png" }, "imageAlt": "a" }""")]
    [InlineData("""{ "text": "x", "image": { "kind": "url", "url": "data:image/png;base64,AAAA" }, "imageAlt": "a" }""")]
    [InlineData("""{ "text": "x", "extra": 1 }""")]
    public void Invalid_hint_cards_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("hint-card", config));
}

public class MorseLampTests
{
    private const string Config = """{ "message": "sos", "unitMs": 250 }""";

    [Fact]
    public void The_view_has_the_blink_pattern_and_never_the_message()
    {
        var type = PuzzleHelpers.Type("morse-lamp");
        type.ValidateConfig(J(Config), "$");

        var view = type.View(J(Config), PuzzleHelpers.Fresh);

        // s = ...  o = ---  s = ...   (on/off lengths in units, 3 between letters)
        Assert.Equal([1, 1, 1, 1, 1, 3, 3, 1, 3, 1, 3, 3, 1, 1, 1, 1, 1], view["units"]!.AsArray().Select(n => (int)n!).ToArray());
        Assert.Equal(250, (int?)view["unitMs"]);
        Assert.DoesNotContain("sos", view.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.False(type.Interactive);
    }

    [Fact]
    public void Words_are_separated_by_seven_units_and_danish_letters_work()
    {
        Assert.Equal([1, 7, 1], MorseLamp_Units("e e"));
        Assert.Equal([1, 1, 3, 1, 1, 1, 3], MorseLamp_Units("æ")); // .-.-
    }

    private static int[] MorseLamp_Units(string message)
    {
        var view = PuzzleHelpers.Type("morse-lamp").View(J($$"""{ "message": "{{message}}" }"""), PuzzleHelpers.Fresh);
        return view["units"]!.AsArray().Select(n => (int)n!).ToArray();
    }

    [Theory]
    [InlineData("""{ "message": 5 }""")] // not text (an empty message is saved and reported as to do instead)
    [InlineData("""{ "message": "hello!" }""")]
    [InlineData("""{ "message": "ü" }""")]
    [InlineData("""{ "message": "ok", "unitMs": 10 }""")]
    [InlineData("""{ "message": "ok", "unitMs": 99999 }""")]
    [InlineData("""{ "message": "ok", "unitMs": "fast" }""")]
    [InlineData("""{ "message": "abcdefghijklmnopqrstuvwxyz abcdefghijklmnop" }""")] // over 40 characters
    public void Invalid_messages_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("morse-lamp", config));
}

public class SequenceMemoryTests
{
    private const string Config = """{ "pads": 4, "sequence": [2, 0, 3], "prompt": "Repeat it" }""";

    [Fact]
    public void The_view_shows_only_the_current_round_never_the_rest()
    {
        var type = PuzzleHelpers.Type("sequence-memory");

        var view = type.View(J(Config), PuzzleHelpers.Fresh);

        Assert.Equal([2], view["show"]!.AsArray().Select(n => (int)n!).ToArray());
        Assert.Equal(1, (int?)view["round"]);
        Assert.Equal(3, (int?)view["rounds"]);
        Assert.DoesNotContain("sequence", view.ToJsonString());
    }

    [Fact]
    public void Correct_repeats_grow_the_round_until_solved()
    {
        var (r1, s1) = PuzzleHelpers.Play("sequence-memory", Config, "[2]", PuzzleHelpers.Fresh);
        var (r2, s2) = PuzzleHelpers.Play("sequence-memory", Config, "[2, 0]", s1);
        var (r3, _) = PuzzleHelpers.Play("sequence-memory", Config, "[2, 0, 3]", s2);

        Assert.Equal(AttemptStatus.Progress, r1.Status);
        Assert.Equal(AttemptStatus.Progress, r2.Status);
        Assert.Equal(AttemptStatus.Solved, r3.Status);
        Assert.Equal([2, 0, 3], PuzzleHelpers.Type("sequence-memory").View(J(Config), s2)["show"]!.AsArray().Select(n => (int)n!).ToArray());
    }

    [Fact]
    public void A_mistake_goes_back_to_the_first_round()
    {
        var (_, s1) = PuzzleHelpers.Play("sequence-memory", Config, "[2]", PuzzleHelpers.Fresh);

        var (wrong, back) = PuzzleHelpers.Play("sequence-memory", Config, "[2, 1]", s1);

        Assert.Equal(AttemptStatus.Wrong, wrong.Status);
        Assert.Equal("wrong", wrong.Feedback);
        Assert.Equal(1, (int?)PuzzleHelpers.Type("sequence-memory").View(J(Config), back)["round"]);
    }

    [Theory]
    [InlineData("[]")] // too short for round 1
    [InlineData("[2, 0]")] // too long for round 1
    [InlineData("[0]")]
    public void Wrong_lengths_and_pads_fail_without_changing_state(string input)
    {
        var (result, _) = PuzzleHelpers.Play("sequence-memory", Config, input, PuzzleHelpers.Fresh);

        Assert.Equal(AttemptStatus.Wrong, result.Status);
        Assert.Null(result.NewState); // already in round 1, nothing to store
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"2\"")]
    [InlineData("2")]
    [InlineData("[\"2\"]")]
    [InlineData("[4]")] // no such pad
    [InlineData("[-1]")]
    [InlineData("[1.5]")]
    public void Malformed_input_is_invalid_not_wrong(string input) =>
        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("sequence-memory", Config, input));

    [Fact]
    public void Absurdly_long_input_is_invalid()
    {
        var input = "[" + string.Join(",", Enumerable.Repeat(0, 31)) + "]";

        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("sequence-memory", Config, input));
    }

    [Fact]
    public void Tampered_stored_state_falls_back_to_the_first_round()
    {
        var bad = new BlockStatus(false, J("""{ "round": 99 }"""));

        Assert.Equal(1, (int?)PuzzleHelpers.Type("sequence-memory").View(J(Config), bad)["round"]);
    }

    [Fact]
    public void A_start_length_skips_the_early_rounds()
    {
        var config = """{ "pads": 4, "sequence": [2, 0, 3], "startLength": 2 }""";

        Assert.Equal(2, (int?)PuzzleHelpers.Type("sequence-memory").View(J(config), PuzzleHelpers.Fresh)["round"]);
    }

    [Theory]
    [InlineData("""{ "pads": 1, "sequence": [0] }""")]
    [InlineData("""{ "pads": 10, "sequence": [0] }""")]
    [InlineData("""{ "pads": 4, "sequence": [] }""")]
    [InlineData("""{ "pads": 4, "sequence": [4] }""")] // pad out of range
    [InlineData("""{ "pads": 4, "sequence": [0], "startLength": 2 }""")]
    [InlineData("""{ "pads": 4, "sequence": [0], "speedMs": 5 }""")]
    [InlineData("""{ "sequence": [0] }""")]
    [InlineData("""{ "pads": 4 }""")]
    public void Invalid_configs_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("sequence-memory", config));
}

public class WireCutTests
{
    private const string Config = """{ "wires": ["red", "blue", "yellow", "black"], "cutOrder": [2, 0] }""";

    [Fact]
    public void Cutting_in_order_solves_it_and_the_view_shows_the_cuts_but_not_the_order()
    {
        var (r1, s1) = PuzzleHelpers.Play("wire-cut", Config, "2", PuzzleHelpers.Fresh);
        var view = PuzzleHelpers.Type("wire-cut").View(J(Config), s1);
        var (r2, _) = PuzzleHelpers.Play("wire-cut", Config, "0", s1);

        Assert.Equal(AttemptStatus.Progress, r1.Status);
        Assert.Equal([2], view["cut"]!.AsArray().Select(n => (int)n!).ToArray());
        Assert.DoesNotContain("cutOrder", view.ToJsonString());
        Assert.Equal(AttemptStatus.Solved, r2.Status);
    }

    [Theory]
    [InlineData("1")] // not part of the solution
    [InlineData("3")]
    public void A_wrong_wire_resets_the_puzzle(string wire)
    {
        var (_, s1) = PuzzleHelpers.Play("wire-cut", Config, "2", PuzzleHelpers.Fresh);

        var (wrong, back) = PuzzleHelpers.Play("wire-cut", Config, wire, s1);

        Assert.Equal(AttemptStatus.Wrong, wrong.Status);
        Assert.Empty(PuzzleHelpers.Type("wire-cut").View(J(Config), back)["cut"]!.AsArray());
    }

    [Fact]
    public void Cutting_in_the_wrong_order_is_wrong()
    {
        var (wrong, _) = PuzzleHelpers.Play("wire-cut", Config, "0", PuzzleHelpers.Fresh); // 2 must come first

        Assert.Equal(AttemptStatus.Wrong, wrong.Status);
    }

    [Fact]
    public void Cutting_the_wrong_wire_first_stores_nothing()
    {
        var (wrong, _) = PuzzleHelpers.Play("wire-cut", Config, "1", PuzzleHelpers.Fresh);

        Assert.Equal(AttemptStatus.Wrong, wrong.Status);
        Assert.Null(wrong.NewState);
    }

    [Fact]
    public void Cutting_a_cut_wire_again_changes_nothing()
    {
        var (_, s1) = PuzzleHelpers.Play("wire-cut", Config, "2", PuzzleHelpers.Fresh);

        var (again, _) = PuzzleHelpers.Play("wire-cut", Config, "2", s1);

        Assert.Equal(AttemptStatus.Progress, again.Status);
        Assert.Null(again.NewState);
    }

    [Theory]
    [InlineData("4")]
    [InlineData("-1")]
    [InlineData("\"0\"")]
    [InlineData("null")]
    [InlineData("[0]")]
    [InlineData("1.5")]
    public void Malformed_input_is_invalid(string input) =>
        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("wire-cut", Config, input));

    [Fact]
    public void Tampered_stored_state_is_ignored()
    {
        var bad = new BlockStatus(false, J("""{ "cut": [9, "x"] }"""));

        Assert.Empty(PuzzleHelpers.Type("wire-cut").View(J(Config), bad)["cut"]!.AsArray());
    }

    [Theory]
    [InlineData("""{ "wires": ["red"], "cutOrder": [0] }""")] // too few wires
    [InlineData("""{ "wires": ["red", "pink"], "cutOrder": [0] }""")] // unknown colour
    [InlineData("""{ "wires": ["red", "blue"], "cutOrder": [] }""")]
    [InlineData("""{ "wires": ["red", "blue"], "cutOrder": [2] }""")]
    [InlineData("""{ "wires": ["red", "blue"], "cutOrder": [0, 0] }""")]
    [InlineData("""{ "wires": ["red", "blue"], "cutOrder": [0, 1, 0] }""")]
    [InlineData("""{ "wires": ["red", "blue", "red", "blue", "red", "blue", "red", "blue", "red"], "cutOrder": [0] }""")]
    [InlineData("""{ "wires": ["red", "blue"] }""")]
    public void Invalid_configs_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("wire-cut", config));
}

public class ColourMatchTests
{
    private const string Config = """{ "target": "#336699", "tolerance": 10 }""";

    [Theory]
    [InlineData("""{ "r": 51, "g": 102, "b": 153 }""", AttemptStatus.Solved)]
    [InlineData("""{ "r": 55, "g": 104, "b": 150 }""", AttemptStatus.Solved)] // within tolerance
    [InlineData("""{ "r": 51, "g": 102, "b": 170 }""", AttemptStatus.Wrong)] // blue is 17 away
    [InlineData("""{ "r": 0, "g": 0, "b": 0 }""", AttemptStatus.Wrong)]
    public void The_mix_must_be_within_tolerance_of_the_target(string input, AttemptStatus expected) =>
        Assert.Equal(expected, PuzzleHelpers.Type("colour-match").Attempt(J(Config), J(input), PuzzleHelpers.Fresh).Status);

    [Fact]
    public void A_miss_says_only_wrong_so_the_colour_cannot_be_found_by_trial()
    {
        var result = PuzzleHelpers.Type("colour-match").Attempt(J(Config), J("""{ "r": 0, "g": 0, "b": 0 }"""), PuzzleHelpers.Fresh);

        Assert.Equal("wrong", result.Feedback);
        Assert.Null(result.NewState);
    }

    [Fact]
    public void The_default_tolerance_applies_when_none_is_given()
    {
        var config = """{ "target": "#000000" }""";

        Assert.Equal(AttemptStatus.Solved, PuzzleHelpers.Type("colour-match").Attempt(J(config), J("""{ "r": 20, "g": 20, "b": 20 }"""), PuzzleHelpers.Fresh).Status);
        Assert.Equal(AttemptStatus.Wrong, PuzzleHelpers.Type("colour-match").Attempt(J(config), J("""{ "r": 30, "g": 30, "b": 30 }"""), PuzzleHelpers.Fresh).Status);
    }

    [Fact]
    public void The_view_never_shows_the_target()
    {
        var view = PuzzleHelpers.Type("colour-match").View(J(Config), PuzzleHelpers.Fresh).ToJsonString();

        Assert.DoesNotContain("336699", view);
        Assert.DoesNotContain("target", view);
    }

    [Fact]
    public void The_target_is_shown_only_as_a_one_pixel_image_when_the_author_asks()
    {
        var config = """{ "target": "#336699", "showTarget": true }""";

        var view = PuzzleHelpers.Type("colour-match").View(J(config), PuzzleHelpers.Fresh);

        var uri = view["targetImage"]!.GetValue<string>();
        Assert.StartsWith("data:image/png;base64,", uri);
        var png = Convert.FromBase64String(uri["data:image/png;base64,".Length..]);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        var json = view.ToJsonString();
        Assert.DoesNotContain("336699", json); // never the colour code
        Assert.DoesNotContain("\"target\"", json);
    }

    [Fact]
    public void The_png_decodes_to_the_target_colour()
    {
        var png = SinglePixelPng.Build(51, 102, 153);

        // IHDR is 1 x 1 RGB; the one IDAT inflates to filter 0 plus the pixel.
        Assert.Equal([0, 0, 0, 1, 0, 0, 0, 1, 8, 2], png[16..26]);
        var start = System.Text.Encoding.ASCII.GetString(png).IndexOf("IDAT", StringComparison.Ordinal) + 4;
        var length = (png[start - 8] << 24) | (png[start - 7] << 16) | (png[start - 6] << 8) | png[start - 5];
        using var inflated = new System.IO.Compression.ZLibStream(new MemoryStream(png, start, length), System.IO.Compression.CompressionMode.Decompress);
        var pixel = new MemoryStream();
        inflated.CopyTo(pixel);
        Assert.Equal([0, 51, 102, 153], pixel.ToArray());
    }

    [Theory]
    [InlineData("""{ "target": "#336699", "showTarget": false }""")]
    [InlineData("""{ "target": "#336699" }""")]
    public void The_target_image_is_absent_unless_asked_for(string config) =>
        Assert.False(PuzzleHelpers.Type("colour-match").View(J(config), PuzzleHelpers.Fresh).ContainsKey("targetImage"));

    [Theory]
    [InlineData("""{ "r": 1, "g": 2 }""")]
    [InlineData("""{ "r": 1, "g": 2, "b": 256 }""")]
    [InlineData("""{ "r": -1, "g": 2, "b": 3 }""")]
    [InlineData("""{ "r": "1", "g": 2, "b": 3 }""")]
    [InlineData("""{ "r": 1.5, "g": 2, "b": 3 }""")]
    [InlineData("\"#336699\"")]
    [InlineData("[51, 102, 153]")]
    [InlineData("null")]
    public void Malformed_input_is_invalid(string input) =>
        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("colour-match", Config, input));

    [Theory]
    [InlineData("""{ "target": "336699" }""")]
    [InlineData("""{ "target": "#36f" }""")]
    [InlineData("""{ "target": "#gggggg" }""")]
    [InlineData("""{ "target": "#336699", "tolerance": -1 }""")]
    [InlineData("""{ "target": "#336699", "tolerance": 500 }""")]
    [InlineData("""{ "target": "#336699", "tolerance": "high" }""")]
    [InlineData("""{ "target": "#336699", "showTarget": "yes" }""")]
    [InlineData("""{ }""")]
    public void Invalid_configs_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("colour-match", config));
}

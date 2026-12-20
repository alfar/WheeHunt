using System.Text.Json;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;
using static WheeHunts.Domain.Tests.Play.PuzzleHelpers;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// The `chess-diagram` and `cipher` blocks in a virtual scene, as a hint. They are checked like the printed handouts of the same
/// name. What a phone is sent for a cipher is the message written in its code and nothing that says what it stands for.
/// </summary>
public class GeneratedHintBlockTests
{
    private const string Latin = "abcdefghijklmnopqrstuvwxyz";
    private const string Danish = "abcdefghijklmnopqrstuvxyzæøå";

    private static string Cipher(string cipher, string message, string alphabet = Latin, string extra = "") =>
        $$"""{ "cipher": "{{cipher}}", "message": "{{message}}", "alphabet": "{{alphabet}}"{{extra}} }""";

    /// <summary>The lines of the view as one flat text per word, so a test reads like the hint: "8 5 10 | 3".</summary>
    private static string Written(string config)
    {
        var view = Type("cipher").View(J(config), Fresh);
        string Word(System.Text.Json.Nodes.JsonNode? word) => string.Join(" ", word!.AsArray().Select(sign => Sign(sign!.AsObject())));
        string Line(System.Text.Json.Nodes.JsonNode? line) => string.Join(" | ", line!.AsArray().Select(Word));
        return string.Join(" / ", view["lines"]!.AsArray().Select(Line));
    }

    private static string Sign(System.Text.Json.Nodes.JsonObject sign) => (string?)sign["kind"] switch
    {
        "text" => (string)sign["text"]!,
        "braille" => "b" + (string)sign["dots"]!,
        "morse" => (string)sign["code"]!,
        "pigpen" => "p" + (int)sign["index"]!,
        "cistercian" => string.Concat(sign["digits"]!.AsArray().Select(d => (int)d!)),
        _ => "?",
    };

    // ---- The cipher is written, not sent ----

    [Fact]
    public void A1z26_numbers_the_letters_of_the_alphabet_in_the_config()
    {
        Assert.Equal("8 5 10 | 1", Written(Cipher("a1z26", "Hej a", Danish)));
    }

    [Fact]
    public void The_shift_cipher_writes_each_letter_with_the_alphabet_turned_and_leaves_punctuation()
    {
        Assert.Equal("B C D ! | 9", Written(Cipher("shift", "abc! 9", extra: """, "shift": 1""")));
    }

    [Fact]
    public void The_shift_cipher_puts_the_keyword_first()
    {
        // keyword "c", shift 0: the cipher alphabet is c, a, b, d, ...
        Assert.Equal("C A B", Written(Cipher("shift", "abc", extra: """, "keyword": "c", "shift": 0""")));
    }

    [Theory]
    [InlineData("decimal", "97")]
    [InlineData("hex", "61")]
    [InlineData("binary", "01100001")]
    public void Ascii_writes_the_code_in_the_chosen_base(string numberBase, string expected) =>
        Assert.Equal(expected, Written(Cipher("ascii", "a", extra: $$""", "base": "{{numberBase}}" """)));

    [Fact]
    public void Morse_writes_dots_and_dashes_and_the_authors_own_table_replaces_the_standard()
    {
        Assert.Equal("... --- ...", Written(Cipher("morse", "sos")));
        Assert.Equal(".. --- ..", Written(Cipher("morse", "sos", extra: """, "table": { "s": ".." }""")));
    }

    [Fact]
    public void Braille_writes_the_dots_and_a_number_after_the_number_sign()
    {
        Assert.Equal("b1 b12 | b3456 b1 b12", Written(Cipher("braille", "ab 12")));
    }

    [Fact]
    public void Pigpen_gives_the_place_of_the_letter_in_the_alphabet()
    {
        Assert.Equal("p0 p1 p27", Written(Cipher("pigpen", "abå", Danish, """, "style": "grid" """)));
    }

    [Fact]
    public void Cistercian_gives_the_digits_from_units_to_thousands()
    {
        Assert.Equal("4321 | 7000", Written(Cipher("cistercian", "1234 7")));
    }

    [Fact]
    public void Lines_and_words_are_kept()
    {
        Assert.Equal("1 2 / 3", Written(Cipher("a1z26", "ab\\nc")));
    }

    [Fact]
    public void A_key_only_sheet_leaves_a_phone_nothing_to_draw()
    {
        Assert.Equal(string.Empty, Written(Cipher("morse", "sos", extra: """, "showMessage": false""")));
    }

    [Theory]
    [InlineData("a1z26", "hemmelighed", "")]
    [InlineData("shift", "hemmelighed", """, "keyword": "løbetur", "shift": 3""")]
    [InlineData("morse", "hemmelighed", "")]
    [InlineData("braille", "hemmelighed", "")]
    [InlineData("ascii", "hemmelighed", "")]
    [InlineData("pigpen", "hemmelighed", "")]
    public void What_a_phone_is_sent_never_holds_the_plain_message_the_alphabet_or_the_keyword(string cipher, string message, string extra)
    {
        var view = Type("cipher").View(J(Cipher(cipher, message, Danish, extra)), Fresh).ToJsonString();

        Assert.DoesNotContain(message, view);
        Assert.DoesNotContain(Danish, view);
        Assert.DoesNotContain("løbetur", view);
        Assert.DoesNotContain("\"message\"", view);
        Assert.DoesNotContain("\"alphabet\"", view);
        Assert.DoesNotContain("\"source\"", view);
    }

    // ---- Checked like the handout ----

    [Fact]
    public void The_cipher_config_is_checked_as_for_a_handout()
    {
        Assert.Equal("rules.invalid-value", ConfigError("cipher", Cipher("morse", "sos?")));
        Assert.Equal("rules.invalid-value", ConfigError("cipher", Cipher("nope", "sos")));
    }

    [Fact]
    public void The_diagram_config_is_checked_as_for_a_handout()
    {
        Assert.Equal("rules.invalid-value", ConfigError("chess-diagram", """{ "pieces": [ { "square": "z9", "piece": "wK" } ], "highlights": [] }"""));
    }

    [Fact]
    public void Neither_takes_an_attempt()
    {
        Assert.Equal("play.puzzle.not-interactive", InputError("cipher", Cipher("morse", "sos"), "{}"));
        Assert.Equal("play.puzzle.not-interactive", InputError("chess-diagram", """{ "pieces": [], "highlights": [] }""", "{}"));
        Assert.False(Type("cipher").Interactive);
        Assert.False(Type("chess-diagram").Interactive);
    }

    // ---- The chess diagram ----

    [Fact]
    public void The_diagram_view_is_the_board()
    {
        var view = Type("chess-diagram").View(J("""{ "pieces": [ { "square": "e4", "piece": "wK" } ], "highlights": ["d3"], "limit": true }"""), Fresh);

        Assert.Equal("e4", (string?)view["pieces"]![0]!["square"]);
        Assert.Equal("d3", (string?)view["highlights"]![0]);
        Assert.True((bool)view["coordinates"]!);
        Assert.Null(view["limit"]);
    }

    [Fact]
    public void The_diagram_may_leave_out_the_coordinates()
    {
        Assert.False((bool)Type("chess-diagram").View(J("""{ "pieces": [], "highlights": [], "coordinates": false }"""), Fresh)["coordinates"]!);
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void An_empty_message_or_board_on_a_virtual_scene_is_still_to_do()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var scene = hunt.AddScene("Porten", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(scene.Id, J($$"""
            [ { "id": "code", "type": "cipher", "config": {{Cipher("morse", "")}} },
              { "id": "board", "type": "chess-diagram", "config": { "pieces": [], "highlights": [] } } ]
            """), T0);

        var missing = PlanValidator.Validate(hunt).Where(i => i.Code == "hunt.field.missing").Select(i => (i.Subject, i.Parameters!["field"])).ToList();

        Assert.Contains(("code", "message"), missing);
        Assert.Contains(("board", "pieces"), missing);
    }
}

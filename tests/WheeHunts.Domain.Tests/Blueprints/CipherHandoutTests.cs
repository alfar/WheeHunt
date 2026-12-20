using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `cipher` handout block: a message in braille, A1Z26, a shift cipher, ASCII, pigpen, Cistercian numerals or Morse.
/// The config is checked when it is saved, so that whatever is saved can be drawn; an empty message is to do on a hunt only.
/// </summary>
public class CipherHandoutTests
{
    private const string Danish = "abcdefghijklmnopqrstuvxyzæøå";

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Block(string cipher, string message, string extra = "", string alphabet = Danish, string section = "handout") =>
        $$"""{ "id": "code", "section": "{{section}}", "type": "cipher", "config": { "cipher": "{{cipher}}", "message": "{{message}}", "alphabet": "{{alphabet}}"{{extra}} } }""";

    private static (Hunt Hunt, Scene Scene) HuntWithScene()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        return (hunt, hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0));
    }

    private static void Save(Plan plan, Scene scene, string block) => plan.SetSceneSetupBlocks(scene.Id, J($"[ {block} ]"), T0);

    private static void Refused(string block, string pathEnd)
    {
        var (hunt, scene) = HuntWithScene();
        var e = Assert.Throws<RuleParseException>(() => Save(hunt, scene, block));
        Assert.EndsWith(pathEnd, e.Path);
    }

    // ---- What is accepted ----

    [Theory]
    [InlineData("braille", "Hemmeligt æble 12")]
    [InlineData("a1z26", "hemmeligt æble")]
    [InlineData("shift", "Hemmeligt, 2 æbler!")]
    [InlineData("ascii", "Hello, World! 123")]
    [InlineData("pigpen", "hemmeligt æble")]
    [InlineData("cistercian", "1234 56 7")]
    [InlineData("morse", "sos 112")]
    public void Every_cipher_accepts_a_message_it_can_write(string cipher, string message)
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block(cipher, message));

        Assert.Equal("cipher", Assert.Single(scene.SetupBlocks).Type);
    }

    [Fact]
    public void The_alphabet_can_be_changed_and_the_message_follows_it()
    {
        var (hunt, scene) = HuntWithScene();
        const string withoutQ = "abcdefghijklmnoprstuvxyzæøå";

        Save(hunt, scene, Block("pigpen", "hej", ", \"style\": \"grid\"", withoutQ));
        Refused(Block("pigpen", "quiz", ", \"style\": \"grid\"", withoutQ), ".message");
    }

    [Fact]
    public void The_example_keyword_and_shift_are_accepted()
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block("shift", "hemmeligt", ", \"keyword\": \"løbetur\", \"shift\": 10"));

        Assert.Single(scene.SetupBlocks);
    }

    [Fact]
    public void Morse_and_braille_codes_can_be_replaced()
    {
        var (hunt, scene) = HuntWithScene();

        const string withW = "abcdefghijklmnopqrstuvwxyzæøå";
        Save(hunt, scene, Block("morse", "w", ", \"table\": { \"w\": \".--\", \"ch\": \"----\" }", withW));
        Save(hunt, scene, Block("braille", "w", ", \"table\": { \"w\": \"2456\" }", withW));

        Assert.Single(scene.SetupBlocks);
    }

    // ---- What is refused ----

    [Theory]
    [InlineData("rot13")]
    [InlineData("")]
    [InlineData("Morse")]
    public void An_unknown_cipher_is_refused(string cipher) => Refused(Block(cipher, "hej"), ".cipher");

    [Theory]
    [InlineData("braille", "hej!")]
    [InlineData("a1z26", "hej 12")]
    [InlineData("pigpen", "hej, du")]
    [InlineData("morse", "hej ü")]
    [InlineData("ascii", "æble")]
    [InlineData("cistercian", "hej")]
    [InlineData("shift", "hej #")]
    public void A_character_the_code_cannot_write_is_refused(string cipher, string message) => Refused(Block(cipher, message), ".message");

    [Theory]
    [InlineData("12345")]
    [InlineData("0000")]
    [InlineData("12.5")]
    public void A_cistercian_number_has_one_to_four_digits(string message) => Refused(Block("cistercian", message), ".message");

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("aab")]
    [InlineData("ab1")]
    [InlineData("a b")]
    public void The_alphabet_is_distinct_letters_and_at_least_two_for_a_letter_cipher(string alphabet) =>
        Refused(Block("a1z26", "ab", alphabet: alphabet), ".alphabet");

    [Fact]
    public void An_alphabet_of_more_than_forty_letters_is_refused() =>
        Refused(Block("a1z26", "a", alphabet: new string([.. Enumerable.Range(0x430, 41).Select(c => (char)c)])), ".alphabet");

    [Theory]
    [InlineData("gg")]
    [InlineData("l ø")]
    [InlineData("l1")]
    public void The_keyword_uses_alphabet_letters_once_each(string keyword) =>
        Refused(Block("shift", "hej", $", \"keyword\": \"{keyword}\""), ".keyword");

    [Theory]
    [InlineData(28)]
    [InlineData(-1)]
    public void The_shift_stays_inside_the_alphabet(int shift) => Refused(Block("shift", "hej", $", \"shift\": {shift}"), ".shift");

    [Fact]
    public void A_pigpen_style_holds_a_limited_number_of_letters()
    {
        Refused(Block("pigpen", "hej", ", \"style\": \"grid\""), ".alphabet");
        Refused(Block("pigpen", "hej", ", \"style\": \"crosses\"", "abcdefghijklmnopqrstuvwxyzæ"), ".alphabet");
        Refused(Block("pigpen", "hej", ", \"style\": \"diamond\"", "abc"), ".style");
    }

    [Theory]
    [InlineData("""{ "w": ".x" }""", "morse", ".table.w")]
    [InlineData("""{ "w": "" }""", "morse", ".table.w")]
    [InlineData("""{ "w": "21" }""", "braille", ".table.w")]
    [InlineData("""{ "w": "7" }""", "braille", ".table.w")]
    [InlineData("""{ "w": "1122" }""", "braille", ".table.w")]
    [InlineData("""{ "wxy": ".-" }""", "morse", ".table.wxy")]
    [InlineData("""{ "w": ".-" }""", "a1z26", ".table")]
    public void A_replacement_table_must_fit_its_cipher(string table, string cipher, string pathEnd) =>
        Refused(Block(cipher, "hej", $", \"table\": {table}"), pathEnd);

    [Theory]
    [InlineData(", \"base\": \"octal\"", ".base")]
    [InlineData(", \"showKey\": \"yes\"", ".showKey")]
    [InlineData(", \"colour\": \"red\"", "")]
    public void Wrong_flags_and_unknown_properties_are_refused(string extra, string pathEnd)
    {
        var (hunt, scene) = HuntWithScene();

        var e = Assert.Throws<RuleParseException>(() => Save(hunt, scene, Block("ascii", "hej", extra)));

        Assert.EndsWith(pathEnd, e.Path);
    }

    [Theory]
    [InlineData("decimal")]
    [InlineData("hex")]
    [InlineData("binary")]
    public void Ascii_can_be_written_in_three_bases(string numberBase)
    {
        var (hunt, scene) = HuntWithScene();

        Save(hunt, scene, Block("ascii", "Hej", $", \"base\": \"{numberBase}\""));

        Assert.Single(scene.SetupBlocks);
    }

    [Theory]
    [InlineData("setup")]
    [InlineData("runbook")]
    [InlineData("reset")]
    public void The_cipher_is_a_handout_and_belongs_nowhere_else(string section) => Refused(Block("morse", "sos", section: section), ".section");

    [Fact]
    public void A_virtual_scene_may_hold_the_cipher_as_a_hint_and_its_config_is_checked_as_on_a_handout()
    {
        var (hunt, scene) = HuntWithScene();

        hunt.SetSceneBlocks(scene.Id, J($$"""[ { "id": "code", "type": "cipher", "config": { "cipher": "morse", "message": "sos", "alphabet": "{{Danish}}" } } ]"""), T0);

        Assert.Throws<RuleParseException>(() => hunt.SetSceneBlocks(
            scene.Id, J($$"""[ { "id": "code", "type": "cipher", "config": { "cipher": "morse", "message": "sos?", "alphabet": "{{Danish}}" } } ]"""), T0));
    }

    // ---- What a hunt still has to do ----

    [Fact]
    public void A_hunt_lists_an_empty_message_as_to_do_but_a_blueprint_does_not()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block("morse", "  "));

        var issue = Assert.Single(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        Assert.Equal(("code", scene.Id.ToString(), "message"), (issue.Subject, issue.Parameters!["scene"], issue.Parameters["field"]));
        Assert.True(PlanValidator.IsUnfinished(hunt));

        var blueprint = Blueprint.Create(Owner, "Kode", null, "da", T0);
        var bpScene = blueprint.AddScene("Brevet", null, SceneMedium.Physical, null, T0);
        Save(blueprint, bpScene, Block("morse", ""));
        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Fact]
    public void A_written_message_is_finished()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block("braille", "hej"));

        Assert.DoesNotContain("hunt.field.missing", PlanValidator.Validate(hunt).Select(i => i.Code));
    }
}

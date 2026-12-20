using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Rules;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// The `letter-grid` handout block: a grid of letters with a word hidden in it, and a mask that shows only the word. The
/// server checks that the word really sits where the positions say; an empty word is to do on a hunt only.
/// </summary>
public class LetterGridTests
{
    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // 3 x 3: the word "KAT" sits at 0, 4 and 8.
    private const string Letters = "KBCDAFGHT";

    private static string Block(string word = "KAT", string letters = Letters, string positions = "[0, 4, 8]", int columns = 3, int rows = 3,
        string mask = "cutout", string extra = "", string section = "handout") =>
        $$"""{ "id": "lg", "section": "{{section}}", "type": "letter-grid", "config": { "word": "{{word}}", "columns": {{columns}}, "rows": {{rows}}, "letters": "{{letters}}", "positions": {{positions}}, "mask": "{{mask}}"{{extra}} } }""";

    private static (Hunt Hunt, Scene Scene) HuntWithScene()
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        return (hunt, hunt.AddScene("Porten", null, SceneMedium.Physical, null, T0));
    }

    private static void Save(Plan plan, Scene scene, string block) => plan.SetSceneSetupBlocks(scene.Id, J($"[ {block} ]"), T0);

    private static void Refused(string block)
    {
        var (hunt, scene) = HuntWithScene();
        Assert.Throws<RuleParseException>(() => Save(hunt, scene, block));
    }

    [Theory]
    [InlineData("cutout")]
    [InlineData("marked")]
    public void A_word_in_its_grid_is_accepted(string mask)
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block(mask: mask));
        Assert.Equal("letter-grid", Assert.Single(scene.SetupBlocks).Type);
    }

    [Fact]
    public void The_word_may_differ_in_case_and_use_danish_letters()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block(word: "æøå", letters: "ÆBCDØFGHÅ"));
        Save(hunt, scene, Block(word: "kat"));
    }

    [Fact]
    public void An_empty_word_is_saved_but_is_to_do_on_a_hunt_only()
    {
        var (hunt, scene) = HuntWithScene();
        Save(hunt, scene, Block(word: "", positions: "[]"));
        Assert.Contains(PlanValidator.Validate(hunt), i => i.Code == "hunt.field.missing");

        var blueprint = Blueprint.Create(Owner, "Plan", null, "da", T0);
        var bScene = blueprint.AddScene("Porten", null, SceneMedium.Physical, null, T0);
        Save(blueprint, bScene, Block(word: "", positions: "[]"));
        Assert.DoesNotContain(PlanValidator.Validate(blueprint), i => i.Code == "hunt.field.missing");
    }

    [Fact]
    public void The_letter_grid_is_a_handout_only()
    {
        Refused(Block(section: "setup"));
    }

    [Theory]
    [InlineData("KAT", "KBCDAFGHT", "[0, 4]")]          // too few squares
    [InlineData("KAT", "KBCDAFGHT", "[0, 4, 8, 9]")]    // too many
    [InlineData("KAT", "KBCDAFGHT", "[4, 0, 8]")]       // not ascending
    [InlineData("KAT", "KBCDAFGHT", "[0, 0, 8]")]       // same square twice
    [InlineData("KAT", "KBCDAFGHT", "[0, 4, 9]")]       // outside the grid
    [InlineData("KAT", "KBCDAFGHT", "[0, 4, -1]")]
    [InlineData("KAT", "KBCDAFGHT", "[0, 3, 8]")]       // wrong letter
    [InlineData("KAT", "KBCDAFGH", "[0, 4, 8]")]        // letters too short
    [InlineData("KAT", "KBCDAFGHTX", "[0, 4, 8]")]      // letters too long
    [InlineData("KAT", "KBCD1FGHT", "[0, 4, 8]")]       // not a letter
    [InlineData("K T", "KBCDAFGHT", "[0, 4, 8]")]       // a space in the word
    [InlineData("KAT", "KBCDAFGHT", "[\"0\", 4, 8]")]
    public void A_word_that_is_not_where_it_should_be_is_refused(string word, string letters, string positions)
    {
        Refused(Block(word, letters, positions));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    [InlineData(13, 1)]
    public void The_grid_has_a_limited_size(int columns, int rows)
    {
        Refused(Block(word: "", letters: "", positions: "[]", columns: columns, rows: rows));
    }

    [Fact]
    public void A_word_longer_than_the_limit_is_refused()
    {
        var word = new string('A', 31);
        var letters = new string('A', 144);
        Refused(Block(word, letters, "[" + string.Join(",", Enumerable.Range(0, 31)) + "]", columns: 12, rows: 12));
    }

    [Fact]
    public void An_unknown_mask_or_property_is_refused()
    {
        Refused(Block(mask: "cut"));
        Refused(Block(extra: """, "solution": "KAT" """));
    }

    [Fact]
    public void A_missing_property_is_refused()
    {
        var (hunt, scene) = HuntWithScene();
        const string block = """{ "id": "lg", "section": "handout", "type": "letter-grid", "config": { "word": "", "columns": 3, "rows": 3 } }""";
        Assert.Throws<RuleParseException>(() => Save(hunt, scene, block));
    }
}

using System.Text.Json;
using WheeHunts.Domain;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

public class ButtonBlockTests
{
    private const string Config = """{ "label": "I have downloaded it", "text": "Press when the file is saved." }""";

    [Fact]
    public void A_button_is_interactive_and_its_view_carries_only_the_label_and_text()
    {
        var type = PuzzleHelpers.Type("button");
        type.ValidateConfig(J(Config), "$");

        var view = type.View(J(Config), PuzzleHelpers.Fresh);

        Assert.True(type.Interactive);
        Assert.Equal("I have downloaded it", (string?)view["label"]);
        Assert.Equal("Press when the file is saved.", (string?)view["text"]);
        Assert.Null(type.View(J("""{ "label": "Go" }"""), PuzzleHelpers.Fresh)["text"]);
    }

    [Fact]
    public void Pressing_it_solves_it()
    {
        var (result, _) = PuzzleHelpers.Play("button", Config, "true", PuzzleHelpers.Fresh);

        Assert.Equal(AttemptStatus.Solved, result.Status);
        Assert.Null(result.NewState);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("null")]
    [InlineData("\"true\"")]
    [InlineData("1")]
    [InlineData("{}")]
    [InlineData("[true]")]
    public void Anything_but_true_is_invalid(string input) =>
        Assert.Equal("play.attempt.invalid", PuzzleHelpers.InputError("button", Config, input));

    [Theory]
    [InlineData("""{ }""")] // the label is required, even if it may be empty in a draft
    [InlineData("""{ "label": 5 }""")]
    [InlineData("""{ "label": "Go", "extra": 1 }""")]
    [InlineData("""{ "label": "Go", "text": 5 }""")]
    public void Invalid_buttons_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("button", config));

    [Fact]
    public void Texts_that_are_too_long_are_rejected()
    {
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("button", $$"""{ "label": "{{new string('x', 61)}}" }"""));
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("button", $$"""{ "label": "Go", "text": "{{new string('x', 501)}}" }"""));
    }

    [Fact]
    public void An_unfinished_button_is_allowed_but_reports_its_missing_label()
    {
        var type = PuzzleHelpers.Type("button");
        type.ValidateConfig(J("""{ "label": "" }"""), "$");

        Assert.Equal(["label"], type.Missing(J("""{ "label": "" }""")));
        Assert.Empty(type.Missing(J(Config)));
    }
}

public class ButtonBlockSessionTests
{
    // A download scene: pressing the button sets a hunt State, and that State is what shows the upload block.
    private static (Domain.Play.Session Session, Domain.Play.Device Device, PlayFixtures F) Playing(string rules = Rules)
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""
            [ { "id": "downloaded", "type": "button", "config": { "label": "Downloaded" } },
              { "id": "upload", "type": "text", "config": { "text": "Upload here" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "downloaded" }, "value": true } } ]
            """), T0);
        f.Blueprint.SetRules(J(rules), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        return (session, device, f);
    }

    private const string Rules = """
        { "interactions": [
          { "id": "mark", "on": { "type": "puzzleSolved", "puzzle": "downloaded" },
            "effects": [ { "type": "setState", "ref": { "scope": "hunt", "name": "downloaded" }, "value": true } ] } ] }
        """;

    private static readonly JsonElement Pressed = JsonSerializer.SerializeToElement(true);

    [Fact]
    public void Pressing_the_button_runs_its_rule_and_the_state_shows_the_hidden_block()
    {
        var (session, device, _) = Playing();
        Assert.Equal(["downloaded"], session.View(device, T0).Scene!.Blocks.Select(b => b.Id));

        var outcome = session.Attempt(device, "downloaded", Pressed, T0);

        Assert.Equal(AttemptStatus.Solved, outcome.Status);
        var blocks = session.View(device, T0).Scene!.Blocks;
        Assert.Equal(["downloaded", "upload"], blocks.Select(b => b.Id));
        Assert.True(blocks[0].Solved);
    }

    [Fact]
    public void Pressing_it_twice_fires_the_rule_once()
    {
        // The rule counts the presses: a second press must not add to it.
        var (session, device, _) = Playing("""
            { "interactions": [
              { "id": "count", "on": { "type": "puzzleSolved", "puzzle": "downloaded" },
                "effects": [ { "type": "changeState", "ref": { "scope": "hunt", "name": "presses" }, "by": 1 } ] } ] }
            """);
        session.Attempt(device, "downloaded", Pressed, T0);
        var version = session.Version;

        var again = session.Attempt(device, "downloaded", Pressed, T0);

        Assert.Equal(AttemptStatus.Solved, again.Status);
        Assert.Equal("already-solved", again.Feedback);
        Assert.Equal(version, session.Version); // nothing was applied, so the counting rule did not run again
    }

    [Fact]
    public void A_malformed_press_changes_nothing()
    {
        var (session, device, _) = Playing();
        var version = session.Version;

        var e = Assert.Throws<DomainException>(() => session.Attempt(device, "downloaded", JsonSerializer.SerializeToElement("yes"), T0));

        Assert.Equal("play.attempt.invalid", e.Code);
        Assert.Equal(version, session.Version);
        Assert.Equal(["downloaded"], session.View(device, T0).Scene!.Blocks.Select(b => b.Id));
    }

    [Fact]
    public void A_button_that_is_not_visible_cannot_be_pressed_and_looks_like_one_that_is_not_there()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J("""
            [ { "id": "late", "type": "button", "config": { "label": "Go" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true } } ]
            """), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        var version = session.Version;

        var hidden = Assert.Throws<DomainException>(() => session.Attempt(device, "late", Pressed, T0));
        var missing = Assert.Throws<DomainException>(() => session.Attempt(device, "nothing-like-it", Pressed, T0));

        Assert.Equal("play.puzzle.not-here", hidden.Code);
        Assert.Equal(missing.Message, hidden.Message);
        Assert.Equal(version, session.Version);
    }

    [Fact]
    public void A_button_in_another_scene_cannot_be_pressed()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Box.Id, J("""[ { "id": "far", "type": "button", "config": { "label": "Go" } } ]"""), T0);
        var session = f.StartSession();
        var device = session.Join("hash-1", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        var e = Assert.Throws<DomainException>(() => session.Attempt(device, "far", Pressed, T0));

        Assert.Equal("play.puzzle.not-here", e.Code);
    }
}

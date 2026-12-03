using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>The parent-only content of a Scene: setup manual, run book and reset checklist blocks.</summary>
public class SetupBlockTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private const string Valid = """
        [ { "id": "build", "section": "setup", "type": "text", "config": { "text": "Drill a hole" } },
          { "id": "photo", "section": "setup", "type": "image", "config": { "image": { "kind": "url", "url": "/img/hole.png" }, "alt": "The hole" } },
          { "id": "ladder", "section": "runbook", "type": "text", "config": { "text": "First hint, then the code" } },
          { "id": "relock", "section": "reset", "type": "text", "config": { "text": "Set the lock to 000" } } ]
        """;

    private static JsonElement J(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static Blueprint BlueprintWithScene(out Scene scene)
    {
        var bp = Blueprint.Create(Owner, "Plan", null, "da", T0);
        scene = bp.AddScene("Kassen", null, SceneMedium.Physical, null, T0);
        return bp;
    }

    private static RuleParseException Rejected(Action action) => Assert.Throws<RuleParseException>(action);

    [Fact]
    public void A_scene_starts_without_setup_blocks()
    {
        BlueprintWithScene(out var scene);

        Assert.Empty(scene.SetupBlocks);
        Assert.Equal("[]", scene.SetupBlocksJson);
    }

    [Fact]
    public void Setup_blocks_keep_their_section_and_order()
    {
        var bp = BlueprintWithScene(out var scene);

        bp.SetSceneSetupBlocks(scene.Id, J(Valid), T0);

        Assert.Equal(["build", "photo", "ladder", "relock"], scene.SetupBlocks.Select(b => b.Id));
        Assert.Equal(["setup", "setup", "runbook", "reset"], scene.SetupBlocks.Select(b => b.Section));
    }

    [Fact]
    public void Setup_blocks_are_separate_from_the_blocks_players_see()
    {
        var bp = BlueprintWithScene(out var scene);
        bp.SetSceneBlocks(scene.Id, J("""[ { "id": "intro", "type": "text", "config": { "text": "Hello players" } } ]"""), T0);

        bp.SetSceneSetupBlocks(scene.Id, J(Valid), T0);

        Assert.Equal(["intro"], scene.Blocks.Select(b => b.Id));
        Assert.DoesNotContain("Drill a hole", scene.BlocksJson);
        Assert.Contains("Drill a hole", scene.SetupBlocksJson);

        // And replacing the player layout leaves the parent content alone.
        bp.SetSceneBlocks(scene.Id, J("[]"), T0);
        Assert.Equal(4, scene.SetupBlocks.Count);
    }

    [Fact]
    public void A_setup_block_may_reuse_an_id_from_the_player_blocks_or_another_scene()
    {
        var bp = BlueprintWithScene(out var scene);
        var other = bp.AddScene("Hallen", null, SceneMedium.Physical, null, T0);
        bp.SetSceneBlocks(other.Id, J("""[ { "id": "build", "type": "text", "config": { "text": "x" } } ]"""), T0);

        bp.SetSceneSetupBlocks(scene.Id, J(Valid), T0);
        bp.SetSceneSetupBlocks(other.Id, J(Valid), T0);

        Assert.Equal(4, scene.SetupBlocks.Count);
        Assert.Equal(4, other.SetupBlocks.Count);
    }

    [Theory]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "code-word", "config": { "answer": "x" } } ]""", "rules.not-allowed", "$[0].type")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "wire-cut", "config": {} } ]""", "rules.not-allowed", "$[0].type")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "hint-card", "config": { "text": "x" } } ]""", "rules.not-allowed", "$[0].type")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "hologram", "config": {} } ]""", "rules.unknown-type", "$[0].type")]
    [InlineData("""[ { "id": "a", "section": "party", "type": "text", "config": { "text": "x" } } ]""", "rules.invalid-value", "$[0].section")]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x" } } ]""", "rules.missing-property", "$[0].section")]
    [InlineData("""[ { "section": "setup", "type": "text", "config": { "text": "x" } } ]""", "rules.missing-property", "$[0].id")]
    [InlineData("""[ { "id": "a/b", "section": "setup", "type": "text", "config": { "text": "x" } } ]""", "rules.invalid-value", "$[0].id")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "text" } ]""", "rules.missing-property", "$[0].config")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "text", "config": {} } ]""", "rules.missing-property", "$[0].config.text")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "image", "config": { "image": { "kind": "url", "url": "javascript:alert(1)" }, "alt": "x" } } ]""", "rules.invalid-value", "$[0].config.image.url")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" }, "visibleWhen": { "type": "state" } } ]""", "rules.unknown-property", "$[0].visibleWhen")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } }, { "id": "a", "section": "reset", "type": "text", "config": { "text": "y" } } ]""", "rules.duplicate-id", "$[1].id")]
    [InlineData("""{ "id": "a" }""", "rules.expected-array", "$")]
    public void Invalid_setup_blocks_are_rejected_with_a_code_and_the_path_and_change_nothing(string blocks, string code, string path)
    {
        var bp = BlueprintWithScene(out var scene);
        bp.SetSceneSetupBlocks(scene.Id, J(Valid), T0);

        var e = Rejected(() => bp.SetSceneSetupBlocks(scene.Id, J(blocks), T0.AddHours(1)));

        Assert.Equal(code, e.Code);
        Assert.Equal(path, e.Path);
        Assert.Equal(4, scene.SetupBlocks.Count);
        Assert.Equal(T0, bp.UpdatedAt);
    }

    [Fact]
    public void There_is_a_limit_on_setup_blocks_per_scene()
    {
        var bp = BlueprintWithScene(out var scene);
        var blocks = string.Join(",", Enumerable.Range(0, SetupBlockParser.MaxBlocksPerScene + 1)
            .Select(i => $$"""{ "id": "b{{i}}", "section": "setup", "type": "text", "config": { "text": "x" } }"""));

        var e = Rejected(() => bp.SetSceneSetupBlocks(scene.Id, J($"[{blocks}]"), T0));

        Assert.Equal("rules.invalid-value", e.Code);
        Assert.Empty(scene.SetupBlocks);
    }

    [Fact]
    public void A_scene_that_is_not_in_the_blueprint_is_not_found()
    {
        var bp = BlueprintWithScene(out _);

        var e = Assert.Throws<DomainException>(() => bp.SetSceneSetupBlocks(Guid.NewGuid(), J("[]"), T0));

        Assert.Equal("scene.not-found", e.Code);
    }
}

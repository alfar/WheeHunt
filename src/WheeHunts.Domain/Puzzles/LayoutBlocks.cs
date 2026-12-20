using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

/// <summary>Layout blocks hold other blocks (or nothing) and never take attempts. They are display types.</summary>
internal abstract class LayoutBlock : IBlockType
{
    public abstract string Id { get; }

    public bool Interactive => false;

    public virtual IReadOnlyList<string> Areas => [];

    public virtual bool AllowsChild(IBlockType child) => true;

    public abstract void ValidateConfig(JsonElement config, string path);

    public abstract JsonObject View(JsonElement config, BlockStatus status);

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>
/// A box around other blocks, with an optional title. The <c>machine</c> style is the grey box with a slit from
/// which a reward slides out (design.md, theme). Two areas: <c>default</c> (the content) and <c>output</c> (what the
/// box hands out, such as a receipt). The style decides where the output is drawn, and the player draws it only when
/// something in it is visible.
/// </summary>
internal sealed class BoxBlock : LayoutBlock
{
    // `cut` is for handouts: a dashed border with a pair of scissors on it, for a part of the sheet to cut out.
    private static readonly string[] Styles = ["plain", "card", "machine", "cut"];

    public override string Id => "box";

    public override IReadOnlyList<string> Areas { get; } = ["default", "output"];

    public override void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.OptionalText(o, "title", 100);
        if (o.OptionalString("style") is { } style && !Styles.Contains(style))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.style", $"Use one of: {string.Join(", ", Styles)}.");
        }

        o.Finish();
    }

    public override JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["title"] = config.TryGetProperty("title", out var title) ? title.GetString() : null,
        ["style"] = config.TryGetProperty("style", out var style) ? style.GetString() : "plain",
    };
}

/// <summary>Two columns side by side (stacked on a narrow phone). Areas: <c>left</c> and <c>right</c>. Columns do not nest.</summary>
internal sealed class ColumnsBlock : LayoutBlock
{
    public override string Id => "columns";

    public override IReadOnlyList<string> Areas { get; } = ["left", "right"];

    public override bool AllowsChild(IBlockType child) => child.Id != Id;

    public override void ValidateConfig(JsonElement config, string path) => Obj.Of(config, path).Finish();

    public override JsonObject View(JsonElement config, BlockStatus status) => new();
}

/// <summary>A thin line between two parts of a scene. No children.</summary>
internal sealed class DividerBlock : LayoutBlock
{
    public override string Id => "divider";

    public override void ValidateConfig(JsonElement config, string path) => Obj.Of(config, path).Finish();

    public override JsonObject View(JsonElement config, BlockStatus status) => new();
}

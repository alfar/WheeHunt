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

    public virtual IReadOnlyList<string> Missing(JsonElement config) => [];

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

/// <summary>
/// A picture behind other blocks, for looks: a frame behind a puzzle, a paper behind a note. One area, <c>default</c>.
/// <c>mode</c> says how the <c>image</c> fills the block: <c>cover</c> (the default; scaled to fill, cropped),
/// <c>tile</c> (repeated at its own size) or <c>nine-slice</c> (the picture is cut into a 3 x 3 grid by <c>slice</c>, the
/// widths in pixels of the picture that make the edges: the corners keep their size, the sides repeat along the edges
/// and the middle repeats in both directions, so the box can have any size). <c>padding</c> is the space between the edge
/// and the content (a nine-slice's edges count as well), <c>margin</c> the space around the block; each is
/// <c>{ top, right, bottom, left }</c> in pixels, and a side left out is 0 (padding: 16 when no padding is given at all).
/// </summary>
internal sealed class BackdropBlock : LayoutBlock
{
    private static readonly string[] Modes = ["cover", "tile", "nine-slice"];
    private static readonly string[] SideNames = ["top", "right", "bottom", "left"];
    private const int MaxSpace = 200;
    private const int MaxSlice = 4000;
    private const int DefaultPadding = 16;

    public override string Id => "backdrop";

    public override IReadOnlyList<string> Areas { get; } = ["default"];

    public override void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        MediaReference.ValidateWhole(o, "image");
        var mode = o.OptionalString("mode") ?? "cover";
        if (!Modes.Contains(mode))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.mode", $"Use one of: {string.Join(", ", Modes)}.");
        }

        if (o.Get("slice") is { } slice)
        {
            if (mode != "nine-slice")
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.slice", "A slice is only used by the nine-slice mode.");
            }

            ReadSides(slice, $"{path}.slice", MaxSlice, requireAll: true);
        }

        if (o.Get("padding") is { } padding) ReadSides(padding, $"{path}.padding", MaxSpace, requireAll: false);
        if (o.Get("margin") is { } margin) ReadSides(margin, $"{path}.margin", MaxSpace, requireAll: false);
        o.Finish();
    }

    public override IReadOnlyList<string> Missing(JsonElement config)
    {
        var missing = new List<string>();
        if (MediaReference.IsEmpty(config.GetProperty("image"))) missing.Add("image");
        if (Mode(config) == "nine-slice" && !config.TryGetProperty("slice", out _)) missing.Add("slice");
        return missing;
    }

    public override JsonObject View(JsonElement config, BlockStatus status)
    {
        var mode = Mode(config);
        var hasPadding = config.TryGetProperty("padding", out var padding);
        return new JsonObject
        {
            ["image"] = MediaReference.ToView(config.GetProperty("image")),
            ["mode"] = mode,
            // A nine-slice with no slice yet (a draft) is drawn as cover.
            ["slice"] = config.TryGetProperty("slice", out var slice) ? SidesView(slice, 0) : null,
            ["padding"] = hasPadding ? SidesView(padding, 0) : SidesView(default, DefaultPadding),
            ["margin"] = config.TryGetProperty("margin", out var margin) ? SidesView(margin, 0) : SidesView(default, 0),
        };
    }

    private static string Mode(JsonElement config) =>
        config.TryGetProperty("mode", out var mode) ? mode.GetString()! : "cover";

    private static void ReadSides(JsonElement value, string path, int max, bool requireAll)
    {
        var o = Obj.Of(value, path);
        foreach (var side in SideNames)
        {
            if (o.Get(side) is { } v)
            {
                ConfigChecks.ReadInt(v, $"{path}.{side}", 0, max);
            }
            else if (requireAll)
            {
                throw new RuleParseException("rules.missing-property", $"{path}.{side}", "Give all four sides.");
            }
        }

        o.Finish();
    }

    /// <summary>All four sides, with <paramref name="fallback"/> for one the author left out (or every side for no value).</summary>
    private static JsonObject SidesView(JsonElement value, int fallback)
    {
        var view = new JsonObject();
        foreach (var side in SideNames)
        {
            view[side] = value.ValueKind == JsonValueKind.Object && value.TryGetProperty(side, out var v) ? v.GetInt32() : fallback;
        }

        return view;
    }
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

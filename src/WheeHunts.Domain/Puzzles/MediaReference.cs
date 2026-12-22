using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// One way to say "show this picture", used by every block and item that has an image. A reference is a JSON
/// object with a <c>kind</c>:
/// <list type="bullet">
/// <item><c>asset</c>: <c>{ "kind": "asset", "mediaId": "..." }</c>, an image uploaded to Media. Whether the author may
/// use it (a Blueprint takes only public ones) is checked by the host, which knows Media.</item>
/// <item><c>url</c>: <c>{ "kind": "url", "url": "https://..." }</c>, an external https address or a path on our own site.</item>
/// <item><c>sprite</c>: one cell of a sprite sheet, <c>{ "kind": "sprite", "sheet": {asset or url}, "columns": 4,
/// "rows": 4, "index": 5 }</c>. The cells are numbered from the top left, row by row.</item>
/// <item><c>none</c>: <c>{ "kind": "none" }</c>, a picture still to be chosen. The view shows no image, and the
/// plan validator lists it as to do for a hunt (a blueprint may keep it empty).</item>
/// </list>
/// The domain only stores and checks the value. <see cref="ToView"/> flattens it for the player, and the host
/// turns the <c>mediaId</c> in that into a (signed) address.
/// </summary>
internal static class MediaReference
{
    private static readonly string[] AllKinds = ["asset", "url", "sprite", "none"];
    private static readonly string[] SheetKinds = ["asset", "url"];

    public const int MaxSpriteGrid = 32;

    /// <summary>Throws <see cref="RuleParseException"/> (with the path) unless <paramref name="value"/> is a valid reference.</summary>
    public static void Validate(JsonElement value, string path) => Validate(Obj.Of(value, path), AllKinds);

    /// <summary>The same, for the object property <paramref name="name"/> of <paramref name="parent"/>.</summary>
    public static void Validate(Obj parent, string name) => Validate(parent.Object(name), AllKinds);

    /// <summary>
    /// Like <see cref="Validate(Obj, string)"/>, but without sprite cells: for a picture that is used as a whole
    /// (a background, a border image), where one cell of a sheet cannot be drawn.
    /// </summary>
    public static void ValidateWhole(Obj parent, string name) => Validate(parent.Object(name), WholeKinds);

    private static readonly string[] WholeKinds = ["asset", "url", "none"];

    private static void Validate(Obj o, string[] allowed)
    {
        var kind = o.String("kind");
        if (!allowed.Contains(kind))
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.kind", $"Use one of: {string.Join(", ", allowed)}.");
        }

        switch (kind)
        {
            case "asset":
                ConfigChecks.MediaId(o, "mediaId");
                break;
            case "url":
                ConfigChecks.ImageUrl(o, "url");
                break;
            case "sprite":
                Validate(o.Object("sheet"), SheetKinds);
                var columns = ConfigChecks.Int(o, "columns", 1, MaxSpriteGrid);
                var rows = ConfigChecks.Int(o, "rows", 1, MaxSpriteGrid);
                ConfigChecks.Int(o, "index", 0, (columns * rows) - 1);
                break;
        }

        o.Finish();
    }

    /// <summary>Whether a valid reference is still empty (<c>{ "kind": "none" }</c>).</summary>
    public static bool IsEmpty(JsonElement value) =>
        value.ValueKind == JsonValueKind.Object
        && value.TryGetProperty("kind", out var kind)
        && kind.ValueKind == JsonValueKind.String
        && kind.GetString() == "none";

    /// <summary>
    /// What the player is given for a valid reference: <c>{ "url" }</c>, or <c>{ "mediaId" }</c> for the host to swap
    /// for a <c>url</c>, plus <c>sprite: { columns, rows, index }</c> when the picture is one cell of a sheet. An empty
    /// reference gives <c>null</c>.
    /// </summary>
    public static JsonObject? ToView(JsonElement value)
    {
        switch (value.GetProperty("kind").GetString())
        {
            case "asset":
                return new JsonObject { ["mediaId"] = value.GetProperty("mediaId").GetString() };
            case "url":
                return new JsonObject { ["url"] = value.GetProperty("url").GetString() };
            case "sprite":
                var view = ToView(value.GetProperty("sheet"))!;
                view["sprite"] = new JsonObject
                {
                    ["columns"] = value.GetProperty("columns").GetInt32(),
                    ["rows"] = value.GetProperty("rows").GetInt32(),
                    ["index"] = value.GetProperty("index").GetInt32(),
                };
                return view;
            default:
                return null;
        }
    }
}

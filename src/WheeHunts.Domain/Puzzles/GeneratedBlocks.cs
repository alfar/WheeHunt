using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Blueprints;
namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// A generated handout used as a hint on a phone: the same config, the same checks and the same "still to do" as the printed
/// sheet (the handout type of the same name does them), and nothing to play. The view carries only what the phone draws.
/// </summary>
internal abstract class GeneratedHintBlock : LayoutBlock, IBlockType
{
    // Declaring the interface again is what makes `Missing` (an interface default) reach callers that hold an IBlockType.
    private IHandoutType Handout => HandoutTypes.Find(Id)!;

    public override void ValidateConfig(JsonElement config, string path) => Handout.Validate(config, path);

    public IReadOnlyList<string> Missing(JsonElement config) => Handout.Missing(config);
}

/// <summary>An 8 x 8 chess board with pieces and highlighted squares, for a hint. Nothing in it is secret: the board is the hint.</summary>
internal sealed class ChessDiagramBlock : GeneratedHintBlock
{
    public override string Id => ChessDiagram.TypeName;

    public override JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["pieces"] = JsonNode.Parse(config.GetProperty("pieces").GetRawText()),
        ["highlights"] = JsonNode.Parse(config.GetProperty("highlights").GetRawText()),
        ["coordinates"] = !config.TryGetProperty("coordinates", out var c) || c.ValueKind != JsonValueKind.False,
    };
}

/// <summary>
/// A message in a code, for a hint. The phone is sent the written signs (<see cref="CipherEncoder"/>) and never the plain message, the
/// alphabet or the keyword, so the answer cannot be read from the page. The key chart is not sent: that stays on the printed sheet.
/// Hiding the message on the sheet (a key-only sheet) leaves a phone nothing to draw.
/// </summary>
internal sealed class CipherBlock : GeneratedHintBlock
{
    public override string Id => CipherHandout.TypeName;

    public override JsonObject View(JsonElement config, BlockStatus status)
    {
        var show = !config.TryGetProperty("showMessage", out var s) || s.ValueKind != JsonValueKind.False;
        return new JsonObject
        {
            ["cipher"] = config.GetProperty("cipher").GetString(),
            ["style"] = config.TryGetProperty("style", out var style) ? style.GetString() : null,
            ["lines"] = show ? CipherEncoder.Encode(config) : new JsonArray(),
        };
    }
}

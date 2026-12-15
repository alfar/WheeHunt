using System.Text.Json;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The setup block `qr-pieces` (handout section only): the QR code of one scene, cut into 4, 6 or 9 pieces, of which
/// this block hands out some. Hidden in different places, the pieces are assembled by the children and scanned to enter
/// the scene. The config is <c>{ "scene": "&lt;scene id or empty&gt;", "pieces": 4, "parts": [1, 3] }</c>; a part is a number
/// from 1 to <c>pieces</c>, counted row by row from the top left. An empty scene or no parts is an unfinished field, which
/// a hunt lists as still to do, and a blueprint may leave. Nothing about the code is stored: the sheet is drawn from the scene's card.
/// </summary>
public static class QrPieces
{
    public const string Type = "qr-pieces";

    /// <summary>The piece counts a code can be cut into.</summary>
    public static IReadOnlyList<int> Counts { get; } = [4, 6, 9];

    /// <summary>What a block of this type says: the scene whose code it is, how many pieces it is cut into, and which are handed out.</summary>
    public sealed record Config(Guid? Scene, int Pieces, IReadOnlyList<int> Parts);

    /// <summary>Throws <see cref="RuleParseException"/> when the config has the wrong shape. An empty scene or no parts is allowed.</summary>
    internal static void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var scene = o.DraftString("scene");
        if (scene != string.Empty && !Guid.TryParseExact(scene, "D", out _))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.scene", "Expected the id of a scene, or empty.");
        }

        var pieces = Count(o, path);
        var parts = Obj.Array(o.Required("parts"), $"{path}.parts");
        var seen = new HashSet<int>();
        for (var i = 0; i < parts.Count; i++)
        {
            var part = ConfigChecks.ReadInt(parts[i], $"{path}.parts[{i}]", 1, pieces);
            if (!seen.Add(part))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.parts[{i}]", $"Part {part} is listed twice.");
            }
        }

        o.Finish();
    }

    private static int Count(Obj o, string path)
    {
        var value = o.Required("pieces");
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && Counts.Contains(n)
            ? n
            : throw new RuleParseException("rules.invalid-value", $"{path}.pieces", $"Use one of: {string.Join(", ", Counts)}.");
    }

    /// <summary>The fields still empty, as paths relative to the block: <c>scene</c> and <c>parts</c>.</summary>
    internal static IReadOnlyList<string> Missing(Config config) =>
        [.. (config.Scene is null ? ["scene"] : Array.Empty<string>()), .. (config.Parts.Count == 0 ? ["parts"] : Array.Empty<string>())];

    /// <summary>The config of a block that has already passed <see cref="Validate"/>.</summary>
    public static Config Read(JsonElement config)
    {
        var scene = config.GetProperty("scene").GetString()!;
        return new Config(
            scene == string.Empty ? null : Guid.ParseExact(scene, "D"),
            config.GetProperty("pieces").GetInt32(),
            config.GetProperty("parts").EnumerateArray().Select(p => p.GetInt32()).Order().ToList());
    }
}

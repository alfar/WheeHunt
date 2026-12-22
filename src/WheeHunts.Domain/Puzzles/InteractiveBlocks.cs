using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// A button the player presses once, for example "I have downloaded it". Pressing it solves the block, which raises
/// <c>puzzleSolved</c> for the block's id, so a rule can set State (or the block's solved flag can be used directly in a
/// <c>visibleWhen</c> elsewhere). Nothing on the server depends on what was pressed, so the only accepted input is
/// <c>true</c>. Pressing it again changes nothing (the Session answers "already-solved"). It has no answer to keep secret.
/// </summary>
internal sealed class ButtonBlock : IBlockType
{
    public string Id => "button";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.DraftText(o, "label", 60); // may be empty while the plan is unfinished; see Missing
        ConfigChecks.OptionalText(o, "text", 500);
        ConfigChecks.AllowShowSolved(o);
        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config) =>
        config.GetProperty("label").GetString()!.Length == 0 ? ["label"] : [];

    public JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["showSolved"] = ConfigChecks.ShowSolved(config),
        ["label"] = config.GetProperty("label").GetString(),
        ["text"] = config.TryGetProperty("text", out var text) ? text.GetString() : null,
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status) =>
        input.ValueKind == JsonValueKind.True ? new AttemptResult(AttemptStatus.Solved) : throw AttemptInput.Invalid();
}

/// <summary>
/// Repeat a growing sequence of pads (Simon). The author fixes the whole sequence. The Session keeps the
/// round; the view only ever shows the part for the current round, and a mistake sends the player back to
/// the first round.
/// </summary>
internal sealed class SequenceMemory : IBlockType
{
    private const int MaxLength = 30;

    public string Id => "sequence-memory";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var pads = ConfigChecks.Int(o, "pads", 2, 9);
        var sequence = ConfigChecks.IntList(o, "sequence", 1, MaxLength, 0, pads - 1);
        ConfigChecks.OptionalInt(o, "startLength", 1, sequence.Count, 1);
        ConfigChecks.OptionalInt(o, "speedMs", 200, 3000, 600);
        ConfigChecks.AllowShowSolved(o);
        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public JsonObject View(JsonElement config, BlockStatus status)
    {
        var sequence = Sequence(config);
        var round = Round(config, status);
        return new JsonObject
        {
            ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
            ["pads"] = config.GetProperty("pads").GetInt32(),
            ["speedMs"] = config.TryGetProperty("speedMs", out var speed) ? speed.GetInt32() : 600,
            ["round"] = round,
            ["rounds"] = sequence.Count,
            ["showSolved"] = ConfigChecks.ShowSolved(config),
            ["show"] = new JsonArray(sequence.Take(round).Select(p => (JsonNode)p).ToArray()),
        };
    }

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status)
    {
        var sequence = Sequence(config);
        var pads = config.GetProperty("pads").GetInt32();
        var typed = AttemptInput.Ints(input, MaxLength, 0, pads - 1);
        var round = Round(config, status);
        var start = StartLength(config);

        if (!typed.SequenceEqual(sequence.Take(round)))
        {
            // Back to the first round. Nothing to store if the player was already there.
            return new AttemptResult(AttemptStatus.Wrong, "wrong", round == start ? null : RoundState(start));
        }

        return round >= sequence.Count
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Progress, "next-round", RoundState(round + 1));
    }

    private static List<int> Sequence(JsonElement config) =>
        config.GetProperty("sequence").EnumerateArray().Select(e => e.GetInt32()).ToList();

    private static int StartLength(JsonElement config) =>
        config.TryGetProperty("startLength", out var s) ? s.GetInt32() : 1;

    private static int Round(JsonElement config, BlockStatus status)
    {
        var length = config.GetProperty("sequence").GetArrayLength();
        return status.State is { ValueKind: JsonValueKind.Object } state
            && state.TryGetProperty("round", out var r)
            && r.TryGetInt32(out var round)
            && round >= 1 && round <= length
                ? round
                : StartLength(config);
    }

    private static JsonElement RoundState(int round) => JsonSerializer.SerializeToElement(new { round });
}

/// <summary>
/// Cut the wires in the order a manual says. The author fixes the wires and the order to cut them in; the
/// Session remembers which are cut. Cutting a wrong wire resets the puzzle.
/// </summary>
internal sealed class WireCut : IBlockType
{
    public static readonly string[] Colours = ["red", "blue", "yellow", "green", "black", "white"];

    public string Id => "wire-cut";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var wires = Obj.Array(o.Required("wires"), $"{path}.wires");
        if (wires.Count is < 2 or > 8)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.wires", "Expected 2 to 8 wires.");
        }

        for (var i = 0; i < wires.Count; i++)
        {
            if (wires[i].ValueKind != JsonValueKind.String || !Colours.Contains(wires[i].GetString()))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.wires[{i}]", $"Use one of: {string.Join(", ", Colours)}.");
            }
        }

        ConfigChecks.AllowShowSolved(o);
        var order = ConfigChecks.IntList(o, "cutOrder", 1, wires.Count, 0, wires.Count - 1);
        if (order.Distinct().Count() != order.Count)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.cutOrder", "Each wire can be cut only once.");
        }

        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
        ["wires"] = new JsonArray(config.GetProperty("wires").EnumerateArray().Select(w => (JsonNode?)w.GetString()).ToArray()),
        ["cut"] = new JsonArray(Cut(config, status).Select(i => (JsonNode)i).ToArray()),
        ["showSolved"] = ConfigChecks.ShowSolved(config),
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status)
    {
        var wireCount = config.GetProperty("wires").GetArrayLength();
        var wire = AttemptInput.Int(input, 0, wireCount - 1);
        var order = config.GetProperty("cutOrder").EnumerateArray().Select(e => e.GetInt32()).ToList();
        var cut = Cut(config, status);

        if (cut.Contains(wire))
        {
            return new AttemptResult(AttemptStatus.Progress, "already-cut"); // a repeated tap changes nothing
        }

        if (order[cut.Count] != wire)
        {
            return new AttemptResult(AttemptStatus.Wrong, "wrong", cut.Count == 0 ? null : CutState([]));
        }

        return cut.Count + 1 == order.Count
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Progress, "cut", CutState([.. cut, wire]));
    }

    private static List<int> Cut(JsonElement config, BlockStatus status)
    {
        var wireCount = config.GetProperty("wires").GetArrayLength();
        return status.State is { ValueKind: JsonValueKind.Object } state
            && state.TryGetProperty("cut", out var cut)
            && cut.ValueKind == JsonValueKind.Array
            && cut.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i) && i >= 0 && i < wireCount)
                ? cut.EnumerateArray().Select(e => e.GetInt32()).ToList()
                : [];
    }

    private static JsonElement CutState(IEnumerable<int> cut) => JsonSerializer.SerializeToElement(new { cut });
}

/// <summary>
/// Mix a colour (red, green, blue) to match a target the players find in the real world (a swatch, an
/// object). The check is tolerant: the distance between the colours must be within the tolerance. The
/// target stays on the server unless the author opts in to <c>showTarget</c> (see <see cref="View"/>), and a miss says only "wrong", because a "closer / further" answer would
/// let someone find the colour by trial.
/// </summary>
internal sealed partial class ColourMatch : IBlockType
{
    private const double MaxDistance = 441.7; // black to white

    public string Id => "colour-match";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        if (!HexColour().IsMatch(o.String("target")))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.target", "Use a colour like #1a2b3c.");
        }

        if (o.Get("tolerance") is { } t
            && !(t.ValueKind == JsonValueKind.Number && t.TryGetDouble(out var tolerance) && tolerance >= 0 && tolerance <= MaxDistance))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.tolerance", $"Expected a number from 0 to {MaxDistance:0}.");
        }

        o.OptionalBool("showTarget", false);
        ConfigChecks.AllowShowSolved(o);
        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    /// <summary>
    /// The target colour stays out of the view unless the author set <c>showTarget</c>. Then the phone draws it
    /// next to the player's mix (a printed colour never looks like the one on a screen), but as a one-pixel image
    /// (<c>targetImage</c>, a data URI), never as a colour code. That keeps the value out of the payload and the
    /// page source; it is not secrecy, because anyone can read a pixel, and the tolerant check still answers only "wrong".
    /// </summary>
    public JsonObject View(JsonElement config, BlockStatus status)
    {
        var view = new JsonObject
        {
            ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
        };
        if (config.TryGetProperty("showTarget", out var show) && show.ValueKind == JsonValueKind.True)
        {
            var target = config.GetProperty("target").GetString()!;
            view["targetImage"] = SinglePixelPng.DataUri(Hex(target, 1), Hex(target, 3), Hex(target, 5));
        }

        view["showSolved"] = ConfigChecks.ShowSolved(config);
        return view;
    }

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status)
    {
        if (input.ValueKind != JsonValueKind.Object)
        {
            throw AttemptInput.Invalid();
        }

        var mixed = (Channel(input, "r"), Channel(input, "g"), Channel(input, "b"));
        var target = config.GetProperty("target").GetString()!;
        var wanted = (Hex(target, 1), Hex(target, 3), Hex(target, 5));
        var tolerance = config.TryGetProperty("tolerance", out var t) ? t.GetDouble() : 40;

        var dr = mixed.Item1 - wanted.Item1;
        var dg = mixed.Item2 - wanted.Item2;
        var db = mixed.Item3 - wanted.Item3;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db)) <= tolerance
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Wrong, "wrong");
    }

    private static int Channel(JsonElement input, string name) =>
        input.TryGetProperty(name, out var v) ? AttemptInput.Int(v, 0, 255) : throw AttemptInput.Invalid();

    private static int Hex(string colour, int at) => Convert.ToInt32(colour.Substring(at, 2), 16);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColour();
}

/// <summary>
/// Drag each picture to its own area (a specimen to its outline, a photo to the place it was taken). The author lists
/// the <c>pairs</c>: the picture to drag (<c>image</c>), a description (<c>alt</c>) and optionally a different picture
/// for the area (<c>target</c>; without one the area shows the same picture, faded). The phone sends
/// <c>{ piece, target }</c> and the server answers right or wrong, so the answer never reaches the phone: a piece is
/// numbered by its place in the list, and an area by that number turned by a secret amount (see <see cref="Shift"/>).
/// The Session keeps which pieces are placed. A wrong drop changes nothing (the piece goes back).
/// </summary>
internal sealed class DragMatch : IBlockType
{
    private const int MinPairs = 2;
    private const int MaxPairs = 12;

    public string Id => "drag-match";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var pairs = Obj.Array(o.Required("pairs"), $"{path}.pairs");
        ConfigChecks.AllowShowSolved(o);
        if (pairs.Count is < MinPairs or > MaxPairs)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.pairs", $"Expected {MinPairs} to {MaxPairs} pairs.");
        }

        for (var i = 0; i < pairs.Count; i++)
        {
            var pair = Obj.Of(pairs[i], $"{path}.pairs[{i}]");
            MediaReference.Validate(pair, "image");
            ConfigChecks.DraftText(pair, "alt", 100); // may be empty while the plan is unfinished; see Missing
            if (pair.Has("target"))
            {
                MediaReference.Validate(pair, "target");
            }

            pair.Finish();
        }

        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config)
    {
        var missing = new List<string>();
        var i = 0;
        foreach (var pair in config.GetProperty("pairs").EnumerateArray())
        {
            if (MediaReference.IsEmpty(pair.GetProperty("image"))) missing.Add($"pairs[{i}].image");
            if (pair.GetProperty("alt").GetString()!.Length == 0) missing.Add($"pairs[{i}].alt");
            if (pair.TryGetProperty("target", out var target) && MediaReference.IsEmpty(target)) missing.Add($"pairs[{i}].target");
            i++;
        }

        return missing;
    }

    /// <summary>
    /// <c>pieces</c> in the author's order and <c>targets</c> in the area order; each target says which piece sits on it
    /// (<c>piece</c>, or null while empty), which a phone may know because that piece was placed correctly.
    /// </summary>
    public JsonObject View(JsonElement config, BlockStatus status)
    {
        var pairs = config.GetProperty("pairs").EnumerateArray().ToList();
        var n = pairs.Count;
        var shift = Shift(config, n);
        var placed = status.Solved ? Enumerable.Range(0, n).ToList() : Placed(config, status);

        var pieces = new JsonArray();
        var targets = new JsonArray();
        for (var i = 0; i < n; i++)
        {
            pieces.Add(new JsonObject
            {
                ["id"] = i,
                ["image"] = MediaReference.ToView(pairs[i].GetProperty("image")),
                ["alt"] = pairs[i].GetProperty("alt").GetString(),
            });
        }

        for (var t = 0; t < n; t++)
        {
            var piece = (t - shift + n) % n;
            var pair = pairs[piece];
            var image = pair.TryGetProperty("target", out var own) ? own : pair.GetProperty("image");
            targets.Add(new JsonObject
            {
                ["id"] = t,
                ["image"] = MediaReference.ToView(image),
                ["piece"] = placed.Contains(piece) ? piece : null,
            });
        }

        return new JsonObject
        {
            ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
            ["pieces"] = pieces,
            ["targets"] = targets,
            ["showSolved"] = ConfigChecks.ShowSolved(config),
        };
    }

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status)
    {
        var n = config.GetProperty("pairs").GetArrayLength();
        if (input.ValueKind != JsonValueKind.Object || input.EnumerateObject().Count() != 2)
        {
            throw AttemptInput.Invalid();
        }

        var piece = Read(input, "piece", n);
        var target = Read(input, "target", n);
        var placed = Placed(config, status);

        if (placed.Contains(piece))
        {
            return new AttemptResult(AttemptStatus.Progress, "already-placed"); // a repeated drop changes nothing
        }

        if ((piece + Shift(config, n)) % n != target)
        {
            return new AttemptResult(AttemptStatus.Wrong, "wrong");
        }

        return placed.Count + 1 == n
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Progress, "placed", PlacedState([.. placed, piece]));
    }

    /// <summary>
    /// How far the areas are turned against the pieces: 1 to n-1, so no area shares its number with its piece. It
    /// comes from the pairs themselves, so it is the same on every call and changes only when the author edits them.
    /// </summary>
    private static int Shift(JsonElement config, int n) =>
        1 + (int)(BitConverter.ToUInt32(SHA256.HashData(Encoding.UTF8.GetBytes(config.GetProperty("pairs").GetRawText()))) % (uint)(n - 1));

    private static int Read(JsonElement input, string name, int n) =>
        input.TryGetProperty(name, out var v) ? AttemptInput.Int(v, 0, n - 1) : throw AttemptInput.Invalid();

    private static List<int> Placed(JsonElement config, BlockStatus status)
    {
        var n = config.GetProperty("pairs").GetArrayLength();
        return status.State is { ValueKind: JsonValueKind.Object } state
            && state.TryGetProperty("placed", out var placed)
            && placed.ValueKind == JsonValueKind.Array
            && placed.EnumerateArray().All(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i) && i >= 0 && i < n)
                ? placed.EnumerateArray().Select(e => e.GetInt32()).Distinct().ToList()
                : [];
    }

    private static JsonElement PlacedState(IEnumerable<int> placed) => JsonSerializer.SerializeToElement(new { placed });
}

using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

public enum AttemptStatus { Wrong, Progress, Solved }

/// <summary>
/// The outcome of one attempt. <see cref="Feedback"/> is a stable code (for example "wrong") that the client
/// turns into a localised message. <see cref="NewState"/> is kept in the Session for multi-round puzzles.
/// </summary>
public sealed record AttemptResult(AttemptStatus Status, string? Feedback = null, JsonElement? NewState = null);

/// <summary>What the Session knows about one puzzle: whether it is solved and any round state it keeps.</summary>
public sealed record BlockStatus(bool Solved, JsonElement? State);

/// <summary>
/// A kind of content block (design document section 5). Static content like text and images are
/// non-interactive ("display") types; the rest accept attempts. Everything here runs on the server, and
/// <see cref="View"/> must never reveal the answer.
/// </summary>
public interface IBlockType
{
    string Id { get; }

    /// <summary>False for display types, which show something and never report back.</summary>
    bool Interactive { get; }

    /// <summary>Throws <see cref="RuleParseException"/> (with the path) when the author's config is not valid.</summary>
    void ValidateConfig(JsonElement config, string path);

    /// <summary>
    /// The fields a hunt must fill before it can be played, and which are still empty: paths relative to the block
    /// (<c>image</c>, <c>answer</c>). A config that passes <see cref="ValidateConfig"/> may still have some, because
    /// a plan can be saved unfinished. Types with nothing to fill in return none.
    /// </summary>
    IReadOnlyList<string> Missing(JsonElement config) => [];

    /// <summary>What the player app is given to draw this block.</summary>
    JsonObject View(JsonElement config, BlockStatus status);

    AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status);

    /// <summary>
    /// The named areas of a container type (<c>default</c> for a wrapper, <c>left</c> and <c>right</c> for two columns).
    /// Empty for every other type, which cannot hold children.
    /// </summary>
    IReadOnlyList<string> Areas => [];

    /// <summary>Whether a block of <paramref name="child"/> may sit inside this container.</summary>
    bool AllowsChild(IBlockType child) => true;

    /// <summary>
    /// What the player app is given when the block also shows something about the game (who the phone plays, what is
    /// carried). Only the status blocks override this; every other type ignores <paramref name="facts"/>.
    /// </summary>
    JsonObject View(JsonElement config, BlockStatus status, Play.SessionFacts facts) => View(config, status);
}

/// <summary>The built-in puzzle types. Third-party types are designed for but not exposed (section 5).</summary>
public static class BlockTypes
{
    private static readonly Dictionary<string, IBlockType> Types = new IBlockType[]
    {
        new TextBlock(),
        new ImageBlock(),
        new CodeWordPuzzle(),
        new HintCard(),
        new MorseLamp(),
        new SequenceMemory(),
        new WireCut(),
        new ColourMatch(),
        new ButtonBlock(),
        new DragMatch(),
        new BoxBlock(),
        new BackdropBlock(),
        new ColumnsBlock(),
        new DividerBlock(),
        new ChessDiagramBlock(),
        new CipherBlock(),
        new CurrentCharacterBlock(),
        new CharacterPickerBlock(),
        new InventoryBlock(),
        new RoomItemsBlock(),
    }.ToDictionary(t => t.Id, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> Ids => Types.Keys;

    public static IBlockType? Find(string id) => Types.GetValueOrDefault(id);
}

internal static class ConfigChecks
{
    /// <summary>
    /// Lets a puzzle config carry <c>showSolved</c>: whether the phone shows the "Solved!" badge once the puzzle is solved
    /// (default off; the puzzle is still drawn, dimmed and inert). Every interactive type calls this and puts
    /// <see cref="ShowSolved"/> in its view.
    /// </summary>
    public static void AllowShowSolved(Obj o) => o.OptionalBool("showSolved", false);

    public static bool ShowSolved(JsonElement config) =>
        config.TryGetProperty("showSolved", out var v) && v.ValueKind == JsonValueKind.True;

    public static string Text(Obj o, string name, int maxLength)
    {
        var value = o.String(name);
        return value.Length <= maxLength
            ? value
            : throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", $"At most {maxLength} characters.");
    }

    /// <summary>Like <see cref="Text"/>, but the text may be empty while the plan is unfinished.</summary>
    public static string DraftText(Obj o, string name, int maxLength)
    {
        var value = o.DraftString(name);
        return value.Length <= maxLength
            ? value
            : throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", $"At most {maxLength} characters.");
    }

    public static string? OptionalText(Obj o, string name, int maxLength)
    {
        var value = o.OptionalString(name);
        return value is null || value.Length <= maxLength
            ? value
            : throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", $"At most {maxLength} characters.");
    }

    /// <summary>Only https addresses or paths on our own site: never javascript: or data: addresses.</summary>
    public static string ImageUrl(Obj o, string name)
    {
        var url = Text(o, name, 2000);
        if (!(url.StartsWith("https://", StringComparison.Ordinal) || (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))))
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", "Use an https:// address or a path starting with a single '/'.");
        }

        return url;
    }

    /// <summary>The id of an uploaded image, as a GUID in its usual 36-character form.</summary>
    public static Guid MediaId(Obj o, string name)
    {
        var text = o.String(name);
        return Guid.TryParseExact(text, "D", out var id) && id != Guid.Empty
            ? id
            : throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", "Expected the id of an uploaded image.");
    }

    public static int ReadInt(JsonElement value, string path, int min, int max) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= min && n <= max
            ? n
            : throw new RuleParseException("rules.invalid-value", path, $"Expected an integer from {min} to {max}.");

    public static int Int(Obj o, string name, int min, int max) => ReadInt(o.Required(name), $"{o.Path}.{name}", min, max);

    public static int OptionalInt(Obj o, string name, int min, int max, int fallback) =>
        o.Get(name) is { } v ? ReadInt(v, $"{o.Path}.{name}", min, max) : fallback;

    public static IReadOnlyList<int> IntList(Obj o, string name, int minCount, int maxCount, int min, int max)
    {
        var path = $"{o.Path}.{name}";
        var items = Obj.Array(o.Required(name), path);
        if (items.Count < minCount || items.Count > maxCount)
        {
            throw new RuleParseException("rules.invalid-value", path, $"Expected {minCount} to {maxCount} items.");
        }

        return items.Select((e, i) => ReadInt(e, $"{path}[{i}]", min, max)).ToList();
    }
}

/// <summary>Reads what a player sent. Anything malformed is <c>play.attempt.invalid</c>, never a server error.</summary>
internal static class AttemptInput
{
    public static IReadOnlyList<int> Ints(JsonElement input, int maxCount, int min, int max)
    {
        if (input.ValueKind == JsonValueKind.Array && input.GetArrayLength() <= maxCount)
        {
            var list = new List<int>();
            foreach (var e in input.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out var n) || n < min || n > max)
                {
                    throw Invalid();
                }

                list.Add(n);
            }

            return list;
        }

        throw Invalid();
    }

    public static int Int(JsonElement input, int min, int max) =>
        input.ValueKind == JsonValueKind.Number && input.TryGetInt32(out var n) && n >= min && n <= max ? n : throw Invalid();

    public static DomainException Invalid() => new("play.attempt.invalid", "That answer is not in a valid format.");
}

/// <summary>Static text. Display type.</summary>
internal sealed class TextBlock : IBlockType
{
    private static readonly string[] Styles = ["body", "heading", "hint"];

    public string Id => "text";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.DraftText(o, "text", 4000); // may be empty while the plan is unfinished; see Missing
        if (o.OptionalString("style") is { } style && !Styles.Contains(style))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.style", $"Use one of: {string.Join(", ", Styles)}.");
        }

        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config) =>
        config.GetProperty("text").GetString()!.Length == 0 ? ["text"] : [];

    public JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["text"] = config.GetProperty("text").GetString(),
        ["style"] = config.TryGetProperty("style", out var style) ? style.GetString() : "body",
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>
/// An image given as a <see cref="MediaReference"/> (<c>image</c>), with a description (<c>alt</c>) and an optional
/// caption. Display type. For an uploaded image the view's <c>image</c> carries the <c>mediaId</c>; the host swaps it
/// for an address (signed if the image is private) when it builds the response, because this domain does not know
/// about Media.
/// </summary>
internal sealed class ImageBlock : IBlockType
{
    public string Id => "image";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        MediaReference.Validate(o, "image");
        ConfigChecks.DraftText(o, "alt", 300); // may be empty while the plan is unfinished; see Missing
        ConfigChecks.OptionalText(o, "caption", 500);
        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config)
    {
        var missing = new List<string>();
        if (MediaReference.IsEmpty(config.GetProperty("image"))) missing.Add("image");
        if (config.GetProperty("alt").GetString()!.Length == 0) missing.Add("alt");
        return missing;
    }

    public JsonObject View(JsonElement config, BlockStatus status)
    {
        return new JsonObject
        {
            ["image"] = MediaReference.ToView(config.GetProperty("image")),
            ["alt"] = config.GetProperty("alt").GetString(),
            ["caption"] = config.TryGetProperty("caption", out var caption) ? caption.GetString() : null,
        };
    }

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>
/// Type a code word (a padlock combination, a word spelled by a chessboard). Compared ignoring case,
/// spacing and accents (but not the Danish letters). The answer never leaves the server.
/// </summary>
internal sealed class CodeWordPuzzle : IBlockType
{
    public string Id => "code-word";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.DraftText(o, "answer", 100); // may be empty while the plan is unfinished; see Missing
        ConfigChecks.AllowShowSolved(o);
        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config) =>
        CodeNormaliser.Normalise(config.GetProperty("answer").GetString()!).Length == 0 ? ["answer"] : [];

    public JsonObject View(JsonElement config, BlockStatus status) => new()
    {
        ["showSolved"] = ConfigChecks.ShowSolved(config),
        ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, BlockStatus status)
    {
        if (input.ValueKind != JsonValueKind.String || input.GetString() is not { Length: > 0 and <= 200 } typed)
        {
            throw new DomainException("play.attempt.invalid", "A code word attempt must be a text of 1 to 200 characters.");
        }

        // A puzzle with no answer yet can never be solved (typing only spaces must not match an empty answer).
        var answer = CodeNormaliser.Normalise(config.GetProperty("answer").GetString()!);
        return answer.Length > 0 && CodeNormaliser.Normalise(typed) == answer
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Wrong, "wrong");
    }
}

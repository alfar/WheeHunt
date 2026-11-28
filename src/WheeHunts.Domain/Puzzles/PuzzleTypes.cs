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
public sealed record PuzzleStatus(bool Solved, JsonElement? State);

/// <summary>
/// A kind of content block (design document section 5). Static content like text and images are
/// non-interactive ("display") types; the rest accept attempts. Everything here runs on the server, and
/// <see cref="View"/> must never reveal the answer.
/// </summary>
public interface IPuzzleType
{
    string Id { get; }

    /// <summary>False for display types, which show something and never report back.</summary>
    bool Interactive { get; }

    /// <summary>Throws <see cref="RuleParseException"/> (with the path) when the author's config is not valid.</summary>
    void ValidateConfig(JsonElement config, string path);

    /// <summary>What the player app is given to draw this block.</summary>
    JsonObject View(JsonElement config, PuzzleStatus status);

    AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status);
}

/// <summary>The built-in puzzle types. Third-party types are designed for but not exposed (section 5).</summary>
public static class PuzzleTypes
{
    private static readonly Dictionary<string, IPuzzleType> Types = new IPuzzleType[]
    {
        new TextBlock(),
        new ImageBlock(),
        new CodeWordPuzzle(),
    }.ToDictionary(t => t.Id, StringComparer.Ordinal);

    public static IReadOnlyCollection<string> Ids => Types.Keys;

    public static IPuzzleType? Find(string id) => Types.GetValueOrDefault(id);
}

internal static class ConfigChecks
{
    public static string Text(Obj o, string name, int maxLength)
    {
        var value = o.String(name);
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
}

/// <summary>Static text. Display type.</summary>
internal sealed class TextBlock : IPuzzleType
{
    private static readonly string[] Styles = ["body", "heading", "hint"];

    public string Id => "text";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.Text(o, "text", 4000);
        if (o.OptionalString("style") is { } style && !Styles.Contains(style))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.style", $"Use one of: {string.Join(", ", Styles)}.");
        }

        o.Finish();
    }

    public JsonObject View(JsonElement config, PuzzleStatus status) => new()
    {
        ["text"] = config.GetProperty("text").GetString(),
        ["style"] = config.TryGetProperty("style", out var style) ? style.GetString() : "body",
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>An image given by address. Uploads and hosting come with the document phase. Display type.</summary>
internal sealed class ImageBlock : IPuzzleType
{
    public string Id => "image";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var url = ConfigChecks.Text(o, "url", 2000);

        // Only https addresses or paths on our own site: never javascript: or data: addresses.
        if (!(url.StartsWith("https://", StringComparison.Ordinal) || (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.url", "Use an https:// address or a path starting with a single '/'.");
        }

        ConfigChecks.Text(o, "alt", 300);
        ConfigChecks.OptionalText(o, "caption", 500);
        o.Finish();
    }

    public JsonObject View(JsonElement config, PuzzleStatus status) => new()
    {
        ["url"] = config.GetProperty("url").GetString(),
        ["alt"] = config.GetProperty("alt").GetString(),
        ["caption"] = config.TryGetProperty("caption", out var caption) ? caption.GetString() : null,
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>
/// Type a code word (a padlock combination, a word spelled by a chessboard). Compared ignoring case,
/// spacing and accents (but not the Danish letters). The answer never leaves the server.
/// </summary>
internal sealed class CodeWordPuzzle : IPuzzleType
{
    public string Id => "code-word";

    public bool Interactive => true;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var answer = ConfigChecks.Text(o, "answer", 100);
        if (CodeNormaliser.Normalise(answer).Length == 0)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.answer", "The answer cannot be empty.");
        }

        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public JsonObject View(JsonElement config, PuzzleStatus status) => new()
    {
        ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status)
    {
        if (input.ValueKind != JsonValueKind.String || input.GetString() is not { Length: > 0 and <= 200 } typed)
        {
            throw new DomainException("play.attempt.invalid", "A code word attempt must be a text of 1 to 200 characters.");
        }

        return CodeNormaliser.Normalise(typed) == CodeNormaliser.Normalise(config.GetProperty("answer").GetString()!)
            ? new AttemptResult(AttemptStatus.Solved)
            : new AttemptResult(AttemptStatus.Wrong, "wrong");
    }
}

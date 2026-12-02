using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// A hint on a card: a few lines of text and optionally a picture, given by address (<c>imageUrl</c>) or uploaded
/// to Media (<c>imageMediaId</c>). Display type.
/// </summary>
internal sealed class HintCard : IPuzzleType
{
    public string Id => "hint-card";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        ConfigChecks.OptionalText(o, "title", 100);
        ConfigChecks.Text(o, "text", 2000);
        if (o.Has("imageUrl") || o.Has("imageMediaId"))
        {
            ConfigChecks.ImageSource(o, "imageUrl", "imageMediaId");
            ConfigChecks.Text(o, "imageAlt", 300); // required with an image, for screen readers
        }
        else if (o.Has("imageAlt"))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.imageAlt", "An image description needs an imageUrl or an imageMediaId.");
        }

        o.Finish();
    }

    public JsonObject View(JsonElement config, PuzzleStatus status)
    {
        JsonObject? image = null;
        if (config.TryGetProperty("imageMediaId", out var mediaId))
        {
            image = new JsonObject { ["mediaId"] = mediaId.GetString(), ["alt"] = config.GetProperty("imageAlt").GetString() };
        }
        else if (config.TryGetProperty("imageUrl", out var url))
        {
            image = new JsonObject { ["url"] = url.GetString(), ["alt"] = config.GetProperty("imageAlt").GetString() };
        }

        return new JsonObject
        {
            ["title"] = config.TryGetProperty("title", out var title) ? title.GetString() : null,
            ["text"] = config.GetProperty("text").GetString(),
            ["image"] = image,
        };
    }

    public AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");
}

/// <summary>
/// A lamp that blinks a message in Morse code. The player decodes it (with a chart) and types the word
/// somewhere else, for example into a code-word block. Display type. The view carries the blink timing
/// only, as alternating on/off lengths in units, so the plain message never leaves the server.
/// </summary>
internal sealed class MorseLamp : IPuzzleType
{
    private const int MaxMessageLength = 40;

    private static readonly Dictionary<char, string> Code = new()
    {
        ['a'] = ".-", ['b'] = "-...", ['c'] = "-.-.", ['d'] = "-..", ['e'] = ".", ['f'] = "..-.", ['g'] = "--.",
        ['h'] = "....", ['i'] = "..", ['j'] = ".---", ['k'] = "-.-", ['l'] = ".-..", ['m'] = "--", ['n'] = "-.",
        ['o'] = "---", ['p'] = ".--.", ['q'] = "--.-", ['r'] = ".-.", ['s'] = "...", ['t'] = "-", ['u'] = "..-",
        ['v'] = "...-", ['w'] = ".--", ['x'] = "-..-", ['y'] = "-.--", ['z'] = "--..",
        ['æ'] = ".-.-", ['ø'] = "---.", ['å'] = ".--.-",
        ['0'] = "-----", ['1'] = ".----", ['2'] = "..---", ['3'] = "...--", ['4'] = "....-",
        ['5'] = ".....", ['6'] = "-....", ['7'] = "--...", ['8'] = "---..", ['9'] = "----.",
    };

    public string Id => "morse-lamp";

    public bool Interactive => false;

    public void ValidateConfig(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var message = ConfigChecks.Text(o, "message", MaxMessageLength);
        foreach (var c in message.ToLowerInvariant())
        {
            if (c != ' ' && !Code.ContainsKey(c))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.message", "Use only letters (a-z, æ, ø, å), digits and spaces.");
            }
        }

        if (message.All(c => c == ' '))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.message", "The message cannot be empty.");
        }

        ConfigChecks.OptionalInt(o, "unitMs", 50, 2000, 300);
        ConfigChecks.OptionalText(o, "prompt", 500);
        o.Finish();
    }

    public JsonObject View(JsonElement config, PuzzleStatus status) => new()
    {
        ["prompt"] = config.TryGetProperty("prompt", out var prompt) ? prompt.GetString() : null,
        ["unitMs"] = config.TryGetProperty("unitMs", out var unit) ? unit.GetInt32() : 300,
        ["units"] = new JsonArray(Units(config.GetProperty("message").GetString()!).Select(u => (JsonNode)u).ToArray()),
    };

    public AttemptResult Attempt(JsonElement config, JsonElement input, PuzzleStatus status) =>
        throw new DomainException("play.puzzle.not-interactive", "This block does not take attempts.");

    /// <summary>
    /// The blink pattern as alternating lengths in units, starting with the lamp on: a dot is 1, a dash 3,
    /// the gap inside a letter 1, between letters 3 and between words 7. There is no trailing gap.
    /// </summary>
    public static IReadOnlyList<int> Units(string message)
    {
        var units = new List<int>();
        var words = message.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var w = 0; w < words.Length; w++)
        {
            if (w > 0) units.Add(7);
            for (var l = 0; l < words[w].Length; l++)
            {
                if (l > 0) units.Add(3);
                var symbols = Code[words[w][l]];
                for (var s = 0; s < symbols.Length; s++)
                {
                    if (s > 0) units.Add(1);
                    units.Add(symbols[s] == '.' ? 1 : 3);
                }
            }
        }

        return units;
    }
}

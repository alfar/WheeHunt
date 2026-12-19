using System.Text.Json;
using System.Text.RegularExpressions;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The handout block <c>cipher</c>: a message written in a code the children decode with a key chart, both printed from
/// the config. The sheet is drawn in the editor; the server only checks that the config can be drawn.
/// <code>
/// { "cipher": "shift", "message": "hemmeligt", "showMessage": true, "showKey": true,
///   "alphabet": "abcdefghijklmnopqrstuvxyzæøå",   // the letters, in order (see below)
///   "keyword": "løbetur", "shift": 10,            // shift only
///   "base": "decimal",                            // ascii only: decimal, hex or binary
///   "style": "grid",                              // pigpen only: grid (three 3 x 3 grids) or crosses (two grids, two crosses)
///   "table": { "w": "2456" } }                    // braille and morse only: codes that replace the standard ones
/// </code>
/// The <c>alphabet</c> is editable because languages differ (Danish A1Z26 has no w and ends with æ, ø, å). It gives the
/// numbering of A1Z26, the rows of the shift cipher, the order of the pigpen cells and the letters of the braille and Morse charts.
/// The shift cipher writes the plain alphabet over the keyword followed by the alphabet turned <c>shift</c> places with the
/// keyword's letters left out. An empty message is an unfinished field.
/// </summary>
public sealed partial class CipherHandout : IHandoutType
{
    public const string TypeName = "cipher";
    public const int MaxMessage = 400;

    public static IReadOnlyList<string> Ciphers { get; } = ["braille", "a1z26", "shift", "ascii", "pigpen", "cistercian", "morse"];

    /// <summary>The ciphers whose letters come from the alphabet.</summary>
    private static readonly HashSet<string> LetterCiphers = ["braille", "a1z26", "shift", "pigpen", "morse"];

    private static readonly string[] Bases = ["decimal", "hex", "binary"];
    private static readonly string[] Styles = ["grid", "crosses"];

    /// <summary>Punctuation a shift cipher leaves as it is.</summary>
    private const string PassThrough = ".,:;!?-'";

    public string Type => TypeName;

    public void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var cipher = o.String("cipher");
        if (!Ciphers.Contains(cipher))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.cipher", $"Use one of: {string.Join(", ", Ciphers)}.");
        }

        var message = o.DraftString("message");
        if (message.Length > MaxMessage)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.message", $"At most {MaxMessage} characters.");
        }

        o.OptionalBool("showMessage", true);
        o.OptionalBool("showKey", true);

        var alphabet = Alphabet(o.DraftString("alphabet"), path);
        if (LetterCiphers.Contains(cipher) && alphabet.Count < 2)
        {
            // An alphabet is part of the unfinished state only for a draft; saving one letter or none is not a code.
            throw new RuleParseException("rules.invalid-value", $"{path}.alphabet", "Give at least two letters.");
        }

        var shift = o.OptionalInt("shift", 0);
        var keyword = o.Has("keyword") ? o.DraftString("keyword").ToLowerInvariant() : string.Empty;
        if (cipher == "shift")
        {
            if (shift is { } s && s >= alphabet.Count)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.shift", $"Use a number below {alphabet.Count}.");
            }

            if (keyword.Distinct().Count() != keyword.Length)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.keyword", "A letter may only appear once in the keyword.");
            }

            if (keyword.Any(c => !alphabet.Contains(c)))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.keyword", "The keyword may only use letters of the alphabet.");
            }
        }

        if (o.OptionalString("base") is { } numberBase && !Bases.Contains(numberBase))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.base", $"Use one of: {string.Join(", ", Bases)}.");
        }

        if (o.OptionalString("style") is { } style)
        {
            if (!Styles.Contains(style))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.style", $"Use one of: {string.Join(", ", Styles)}.");
            }

            // The grids hold 27 letters; the grids and two crosses hold 26.
            if (cipher == "pigpen" && alphabet.Count > (style == "grid" ? 27 : 26))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.alphabet", $"This style draws at most {(style == "grid" ? 27 : 26)} letters.");
            }
        }

        if (o.Has("table"))
        {
            Table(o.Object("table"), cipher, $"{path}.table");
        }

        CheckMessage(message, cipher, alphabet, $"{path}.message");
        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config) =>
        string.IsNullOrWhiteSpace(config.GetProperty("message").GetString()) ? ["message"] : [];

    private static List<char> Alphabet(string alphabet, string path)
    {
        var letters = alphabet.ToLowerInvariant().ToList();
        if (letters.Any(c => !char.IsLetter(c)) || letters.Distinct().Count() != letters.Count || letters.Count > 40)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.alphabet", "Use at most 40 different letters and nothing else.");
        }

        return letters;
    }

    private static void CheckMessage(string message, string cipher, List<char> alphabet, string path)
    {
        var text = message.ToLowerInvariant();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var fine = cipher switch
            {
                "ascii" => c is >= ' ' and <= '~' || c == '\n',
                "cistercian" => char.IsAsciiDigit(c) || c == ' ' || c == '\n',
                _ => c == ' ' || c == '\n' || alphabet.Contains(c)
                    || (cipher is "morse" or "braille" && char.IsAsciiDigit(c))
                    || (cipher == "shift" && (char.IsAsciiDigit(c) || PassThrough.Contains(c))),
            };
            if (!fine)
            {
                throw new RuleParseException("rules.invalid-value", path, $"The character '{message[i]}' cannot be written in this code.");
            }
        }

        if (cipher == "cistercian" && text.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Any(w => w.Length > 4 || w == "0000"))
        {
            throw new RuleParseException("rules.invalid-value", path, "A Cistercian number has one to four digits.");
        }
    }

    private static void Table(Obj table, string cipher, string path)
    {
        if (cipher is not ("braille" or "morse"))
        {
            throw new RuleParseException("rules.not-allowed", path, "Only braille and Morse have a table to change.");
        }

        foreach (var entry in table.Properties())
        {
            var code = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString()! : string.Empty;
            var ok = cipher == "morse"
                ? MorseCode().IsMatch(code)
                : BrailleDots().IsMatch(code) && code.SequenceEqual(code.Distinct().Order());
            if (entry.Name.Length is < 1 or > 2 || !ok)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.{entry.Name}", cipher == "morse" ? "Use dots and dashes, such as .-" : "Use the dot numbers 1 to 6 in order, such as 125.");
            }
        }
    }

    [GeneratedRegex("^[.-]{1,8}$")]
    private static partial Regex MorseCode();

    [GeneratedRegex("^[1-6]{1,6}$")]
    private static partial Regex BrailleDots();
}

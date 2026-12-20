using System.Text.Json;
using System.Text.Json.Nodes;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// Writes the message of a <c>cipher</c> block in its code, so a phone can be shown the encoded message without ever being sent
/// the plain one. The result is lines of words of signs; a sign is a small object with a <c>kind</c> (<c>text</c>, <c>braille</c>,
/// <c>morse</c>, <c>pigpen</c> or <c>cistercian</c>) and what it takes to draw it, and never says which letter it stands for.
/// The editor's <c>encode.ts</c> does the same for the printed handout and the preview, and the tables are the same: keep them in step.
/// A character the code cannot write is left out (the config check refuses those, so it only happens in a draft).
/// </summary>
internal static class CipherEncoder
{
    private static readonly Dictionary<string, string> Morse = new()
    {
        ["a"] = ".-", ["b"] = "-...", ["c"] = "-.-.", ["d"] = "-..", ["e"] = ".", ["f"] = "..-.", ["g"] = "--.", ["h"] = "....",
        ["i"] = "..", ["j"] = ".---", ["k"] = "-.-", ["l"] = ".-..", ["m"] = "--", ["n"] = "-.", ["o"] = "---", ["p"] = ".--.",
        ["q"] = "--.-", ["r"] = ".-.", ["s"] = "...", ["t"] = "-", ["u"] = "..-", ["v"] = "...-", ["w"] = ".--", ["x"] = "-..-",
        ["y"] = "-.--", ["z"] = "--..", ["æ"] = ".-.-", ["ø"] = "---.", ["å"] = ".--.-",
        ["0"] = "-----", ["1"] = ".----", ["2"] = "..---", ["3"] = "...--", ["4"] = "....-", ["5"] = ".....", ["6"] = "-....",
        ["7"] = "--...", ["8"] = "---..", ["9"] = "----.",
    };

    // Dot numbers 1 to 6 (1, 2, 3 down the left, 4, 5, 6 down the right). æ, ø and å are the Danish ones.
    private static readonly Dictionary<string, string> Braille = new()
    {
        ["a"] = "1", ["b"] = "12", ["c"] = "14", ["d"] = "145", ["e"] = "15", ["f"] = "124", ["g"] = "1245", ["h"] = "125",
        ["i"] = "24", ["j"] = "245", ["k"] = "13", ["l"] = "123", ["m"] = "134", ["n"] = "1345", ["o"] = "135", ["p"] = "1234",
        ["q"] = "12345", ["r"] = "1235", ["s"] = "234", ["t"] = "2345", ["u"] = "136", ["v"] = "1236", ["w"] = "2456",
        ["x"] = "1346", ["y"] = "13456", ["z"] = "1356", ["æ"] = "345", ["ø"] = "246", ["å"] = "16",
    };

    private const string BrailleNumberSign = "3456";

    /// <summary>A digit is the letter a to j after the number sign.</summary>
    private const string BrailleDigits = "jabcdefghi";

    /// <summary>Punctuation the shift cipher leaves as it is.</summary>
    private const string PassThrough = ".,:;!?'-";

    public static JsonArray Encode(JsonElement config)
    {
        var cipher = Text(config, "cipher");
        var message = Text(config, "message").ToLowerInvariant();
        var letters = Letters(Text(config, "alphabet"));
        var table = Table(config);
        var shifted = cipher == "shift" ? Shifted(letters, Text(config, "keyword").ToLowerInvariant(), Int(config, "shift")) : [];
        var numberBase = Text(config, "base");

        JsonObject? One(string ch)
        {
            var index = letters.IndexOf(ch);
            switch (cipher)
            {
                case "a1z26":
                    return index < 0 ? null : Sign("text", ("text", (index + 1).ToString()));
                case "shift":
                    if (index >= 0)
                    {
                        return Sign("text", ("text", shifted[index].ToUpperInvariant()));
                    }

                    return ch.Length == 1 && (char.IsAsciiDigit(ch[0]) || PassThrough.Contains(ch[0])) ? Sign("text", ("text", ch)) : null;
                case "ascii":
                    return ch.Length == 1 && ch[0] is >= ' ' and <= '~' ? Sign("text", ("text", AsciiCode(ch[0], numberBase))) : null;
                case "morse":
                    var code = table.GetValueOrDefault(ch) ?? Morse.GetValueOrDefault(ch);
                    return code is not null && (index >= 0 || (ch.Length == 1 && char.IsAsciiDigit(ch[0]))) ? Sign("morse", ("code", code)) : null;
                case "pigpen":
                    return index < 0 ? null : new JsonObject { ["kind"] = "pigpen", ["index"] = index };
                default:
                    return null;
            }
        }

        var lines = new JsonArray();
        foreach (var line in message.Split('\n'))
        {
            var words = new JsonArray();
            foreach (var word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var signs = new JsonArray();
                if (cipher == "cistercian")
                {
                    if (Cistercian(word) is { } digits)
                    {
                        signs.Add(new JsonObject { ["kind"] = "cistercian", ["digits"] = new JsonArray(digits.Select(d => (JsonNode)d).ToArray()) });
                    }
                }
                else if (cipher == "braille")
                {
                    var inNumber = false;
                    foreach (var ch in StringElements(word))
                    {
                        if (ch.Length == 1 && char.IsAsciiDigit(ch[0]))
                        {
                            if (!inNumber)
                            {
                                signs.Add(Sign("braille", ("dots", BrailleNumberSign)));
                            }

                            inNumber = true;
                            signs.Add(Sign("braille", ("dots", Braille[BrailleDigits[ch[0] - '0'].ToString()])));
                        }
                        else
                        {
                            inNumber = false;
                            var dots = letters.Contains(ch) ? table.GetValueOrDefault(ch) ?? Braille.GetValueOrDefault(ch) : null;
                            if (dots is not null)
                            {
                                signs.Add(Sign("braille", ("dots", dots)));
                            }
                        }
                    }
                }
                else
                {
                    foreach (var ch in StringElements(word))
                    {
                        if (One(ch) is { } sign)
                        {
                            signs.Add(sign);
                        }
                    }
                }

                words.Add(signs);
            }

            lines.Add(words);
        }

        return lines;
    }

    private static JsonObject Sign(string kind, (string Name, string Value) field) => new() { ["kind"] = kind, [field.Name] = field.Value };

    // Characters as the strings a person sees (the alphabet and the message hold only BMP letters, but be safe).
    private static List<string> StringElements(string s)
    {
        var list = new List<string>();
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext())
        {
            list.Add((string)e.Current);
        }

        return list;
    }

    private static List<string> Letters(string alphabet) => StringElements(alphabet.ToLowerInvariant()).Distinct().ToList();

    private static List<string> Shifted(List<string> letters, string keyword, int shift)
    {
        var n = letters.Count;
        var rotated = letters.Select((_, i) => letters[(i + (n == 0 ? 0 : shift % n)) % n]).ToList();
        var key = StringElements(keyword).Where(letters.Contains).Distinct().ToList();
        return [.. key, .. rotated.Where(c => !key.Contains(c))];
    }

    private static string AsciiCode(char c, string numberBase) => numberBase switch
    {
        "hex" => ((int)c).ToString("X2"),
        "binary" => Convert.ToString(c, 2).PadLeft(8, '0'),
        _ => ((int)c).ToString(),
    };

    /// <summary>A number's digits from units to thousands, or null when it is not a Cistercian number (one to four digits).</summary>
    private static int[]? Cistercian(string token)
    {
        if (token.Length is < 1 or > 4 || !token.All(char.IsAsciiDigit))
        {
            return null;
        }

        var p = token.PadLeft(4, '0');
        return [p[3] - '0', p[2] - '0', p[1] - '0', p[0] - '0'];
    }

    private static string Text(JsonElement config, string name) =>
        config.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static int Int(JsonElement config, string name) =>
        config.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) && i >= 0 ? i : 0;

    private static Dictionary<string, string> Table(JsonElement config)
    {
        var table = new Dictionary<string, string>();
        if (config.TryGetProperty("table", out var t) && t.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in t.EnumerateObject())
            {
                if (p.Value.ValueKind == JsonValueKind.String)
                {
                    table[p.Name] = p.Value.GetString()!;
                }
            }
        }

        return table;
    }
}

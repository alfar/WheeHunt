using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The handout block <c>letter-grid</c>: a grid of letters with one word hidden in it, and a matching mask. Laid over the
/// letters, the mask shows only the letters of the word (a cut-out sheet with holes, or a transparent sheet with the
/// squares marked), so the children can read the password for a text box.
/// <code>
/// { "word": "FYRTAARN", "columns": 6, "rows": 6, "letters": "KFLRTAEYNRGA...", "positions": [1, 7, 15], "mask": "cutout" }
/// </code>
/// <c>letters</c> is the whole grid in reading order, <c>columns * rows</c> characters, and <c>positions</c> the squares
/// (0-based, in reading order) that hold the letters of <c>word</c>, one each, ascending, so the mask spells the word when it
/// is read from the top left. The editor draws the filler letters from the language of the hunt and stores the result, so a
/// printed sheet never changes when the letter frequencies are tuned later. The server checks that the word really is where
/// the positions say. A grid with no word is an unfinished field.
/// </summary>
public sealed class LetterGrid : IHandoutType
{
    public const string TypeName = "letter-grid";

    /// <summary>The most columns and rows, so the letters stay readable and the mask easy to cut.</summary>
    public const int MaxSize = 12;

    public const int MaxWord = 30;

    public string Type => TypeName;

    public void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var columns = Size(o, "columns", path);
        var rows = Size(o, "rows", path);
        var word = o.DraftString("word");
        var letters = o.DraftString("letters");

        var mask = o.DraftString("mask");
        if (mask is not ("cutout" or "marked"))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.mask", "Use cutout or marked.");
        }

        if (word.Length > MaxWord || word.Any(c => !char.IsLetter(c)))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.word", $"Letters only, at most {MaxWord}.");
        }

        if (letters.Length != columns * rows || letters.Any(c => !char.IsLetter(c)))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.letters", $"Expected {columns * rows} letters, one for each square.");
        }

        var positions = Obj.Array(o.Required("positions"), $"{path}.positions");
        if (positions.Count != word.Length)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.positions", "There must be one square for each letter of the word.");
        }

        var previous = -1;
        for (var i = 0; i < positions.Count; i++)
        {
            var p = positions[i];
            if (p.ValueKind != JsonValueKind.Number || !p.TryGetInt32(out var square) || square <= previous || square >= letters.Length)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.positions[{i}]", "Expected a square of the grid, after the one before.");
            }

            if (char.ToUpperInvariant(letters[square]) != char.ToUpperInvariant(word[i]))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.positions[{i}]", "The square does not hold this letter of the word.");
            }

            previous = square;
        }

        o.Finish();
    }

    /// <summary>Unfinished until there is a word.</summary>
    public IReadOnlyList<string> Missing(JsonElement config) =>
        string.IsNullOrWhiteSpace(config.GetProperty("word").GetString()) ? ["word"] : [];

    private static int Size(Obj o, string name, string path)
    {
        var value = o.Required(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n is >= 1 and <= MaxSize
            ? n
            : throw new RuleParseException("rules.invalid-value", $"{path}.{name}", $"Use a whole number from 1 to {MaxSize}.");
    }
}

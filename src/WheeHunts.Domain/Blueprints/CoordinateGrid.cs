using System.Text.Json;
using System.Text.RegularExpressions;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The handout block <c>coordinate-grid</c>: a grid of hints addressed like squares in a game of battleships. A puzzle
/// gives a coordinate such as D3 (column letter, row number); the children look the square up on the sheet and find the hint.
/// <code>
/// { "columns": 8, "rows": 8,
///   "cells": { "D3": { "text": "Under the stairs", "image": { "kind": "asset", "mediaId": "..." } } },
///   "chain": ["D3", "B7"] }
/// </code>
/// A cell holds a text, an image or both; an empty square is a decoy. A <c>chain</c> is an optional order of squares: each
/// square on it, but the last, is printed with a small arrow and the next coordinate, so one hint leads to the next. The
/// start of the chain is what the earlier puzzle gives the children; the parent's page lists it. An image is a
/// <see cref="MediaReference"/>, so it is checked and kept alive like any other image of a plan. A grid with no filled square is an
/// unfinished field.
/// </summary>
public sealed partial class CoordinateGrid : IHandoutType
{
    public const string TypeName = "coordinate-grid";

    /// <summary>The most columns (A to J) and rows. A hint has to be readable, so the grid stays small.</summary>
    public const int MaxSize = 10;

    public const int MaxText = 60;

    public string Type => TypeName;

    public void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var columns = Size(o, "columns", path);
        var rows = Size(o, "rows", path);

        var cells = o.Object("cells");
        foreach (var cell in cells.Properties())
        {
            var cellPath = $"{path}.cells.{cell.Name}";
            Square(cell.Name, columns, rows, cellPath);
            var c = Obj.Of(cell.Value, cellPath);
            if (c.OptionalString("text") is { } text && text.Length > MaxText)
            {
                throw new RuleParseException("rules.invalid-value", $"{cellPath}.text", $"At most {MaxText} characters.");
            }

            if (c.Has("image"))
            {
                MediaReference.Validate(c, "image");
            }

            c.Finish();
        }

        var chain = Obj.Array(o.Required("chain"), $"{path}.chain");
        var seen = new HashSet<string>();
        for (var i = 0; i < chain.Count; i++)
        {
            var square = chain[i].ValueKind == JsonValueKind.String ? chain[i].GetString()! : string.Empty;
            Square(square, columns, rows, $"{path}.chain[{i}]");
            if (!seen.Add(square))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.chain[{i}]", $"Square {square} is on the chain twice.");
            }
        }

        o.Finish();
    }

    /// <summary>Unfinished until at least one square has a text or a picture.</summary>
    public IReadOnlyList<string> Missing(JsonElement config) =>
        config.GetProperty("cells").EnumerateObject().Any(c => Filled(c.Value)) ? [] : ["cells"];

    private static bool Filled(JsonElement cell) =>
        (cell.TryGetProperty("text", out var text) && !string.IsNullOrWhiteSpace(text.GetString()))
        || (cell.TryGetProperty("image", out var image) && !MediaReference.IsEmpty(image));

    private static int Size(Obj o, string name, string path)
    {
        var value = o.Required(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n is >= 1 and <= MaxSize
            ? n
            : throw new RuleParseException("rules.invalid-value", $"{path}.{name}", $"Use a whole number from 1 to {MaxSize}.");
    }

    /// <summary>A column letter from A and a row number from 1, inside the grid.</summary>
    private static void Square(string square, int columns, int rows, string path)
    {
        var match = SquarePattern().Match(square);
        if (!match.Success || match.Groups[1].Value[0] - 'A' >= columns || int.Parse(match.Groups[2].Value) > rows)
        {
            throw new RuleParseException("rules.invalid-value", path, "Expected a square of the grid, such as D3.");
        }
    }

    [GeneratedRegex("^([A-J])([1-9]|10)$")]
    private static partial Regex SquarePattern();
}

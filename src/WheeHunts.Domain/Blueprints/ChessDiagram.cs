using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The handout block <c>chess-diagram</c>: an 8 x 8 board with pieces and highlighted squares, printed for the children.
/// The config is <c>{ "pieces": [ { "square": "e4", "piece": "wK" } ], "highlights": ["d3"], "limit": true, "coordinates": true }</c>.
/// A square is a file <c>a</c> to <c>h</c> and a rank <c>1</c> to <c>8</c>; a piece is the colour (<c>w</c> or <c>b</c>) and
/// <c>K</c>, <c>Q</c>, <c>R</c>, <c>B</c>, <c>N</c> or <c>P</c>. The position does not have to be a legal game. With
/// <c>limit</c> on, a side may hold no more than the pieces it starts with (one king, one queen, two of each other
/// piece but eight pawns) and no pawn may stand on the first or last rank. An empty board is an unfinished field.
/// </summary>
public sealed class ChessDiagram : IHandoutType
{
    public const string TypeName = "chess-diagram";

    /// <summary>What one side starts with: the most it may hold while the limit is on.</summary>
    public static IReadOnlyDictionary<char, int> StartingCounts { get; } =
        new Dictionary<char, int> { ['K'] = 1, ['Q'] = 1, ['R'] = 2, ['B'] = 2, ['N'] = 2, ['P'] = 8 };

    public string Type => TypeName;

    public void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var limit = o.OptionalBool("limit", false);
        o.OptionalBool("coordinates", true);

        var pieces = Obj.Array(o.Required("pieces"), $"{path}.pieces");
        var squares = new HashSet<string>();
        var counts = new Dictionary<string, int>();
        for (var i = 0; i < pieces.Count; i++)
        {
            var p = Obj.Of(pieces[i], $"{path}.pieces[{i}]");
            var square = Square(p.String("square"), $"{path}.pieces[{i}].square");
            var piece = p.String("piece");
            if (piece.Length != 2 || piece[0] is not ('w' or 'b') || !StartingCounts.ContainsKey(piece[1]))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.pieces[{i}].piece", "Use w or b followed by K, Q, R, B, N or P, such as wK.");
            }

            p.Finish();
            if (!squares.Add(square))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.pieces[{i}].square", $"Square {square} holds two pieces.");
            }

            if (limit)
            {
                if (piece[1] == 'P' && square[1] is '1' or '8')
                {
                    throw new RuleParseException("rules.invalid-value", $"{path}.pieces[{i}].square", "A pawn cannot stand on the first or last rank.");
                }

                counts[piece] = counts.GetValueOrDefault(piece) + 1;
                if (counts[piece] > StartingCounts[piece[1]])
                {
                    throw new RuleParseException("rules.invalid-value", $"{path}.pieces[{i}].piece", $"More than {StartingCounts[piece[1]]} of {piece}.");
                }
            }
        }

        var highlights = Obj.Array(o.Required("highlights"), $"{path}.highlights");
        var marked = new HashSet<string>();
        for (var i = 0; i < highlights.Count; i++)
        {
            var square = Square(highlights[i].ValueKind == JsonValueKind.String ? highlights[i].GetString()! : string.Empty, $"{path}.highlights[{i}]");
            if (!marked.Add(square))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.highlights[{i}]", $"Square {square} is highlighted twice.");
            }
        }

        o.Finish();
    }

    public IReadOnlyList<string> Missing(JsonElement config) =>
        config.GetProperty("pieces").GetArrayLength() == 0 && config.GetProperty("highlights").GetArrayLength() == 0 ? ["pieces"] : [];

    private static string Square(string square, string path) =>
        square.Length == 2 && square[0] is >= 'a' and <= 'h' && square[1] is >= '1' and <= '8'
            ? square
            : throw new RuleParseException("rules.invalid-value", path, "Expected a square from a1 to h8.");
}

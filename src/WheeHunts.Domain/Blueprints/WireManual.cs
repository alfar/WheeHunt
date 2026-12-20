using System.Text.Json;
using WheeHunts.Domain.Puzzles;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// The handout block <c>wire-manual</c>: one page of a bomb-defusal manual, drawn like the <c>wire-cut</c> puzzle it belongs
/// with. It has the same config, <c>{ "wires": ["red", "blue", "yellow"], "cutOrder": [2, 0] }</c>: the wires from top to
/// bottom and the order to cut them in (indexes into <c>wires</c>; a wire not on the list is left alone). The author hands
/// out several of these, only one of which matches the wires of the real puzzle, so the children must find the entry with
/// the right colours to learn the order. Parent-side data: it never reaches a phone. An empty <c>cutOrder</c> is an
/// unfinished field.
/// </summary>
public sealed class WireManual : IHandoutType
{
    public const string TypeName = "wire-manual";

    public string Type => TypeName;

    public void Validate(JsonElement config, string path)
    {
        var o = Obj.Of(config, path);
        var wires = Obj.Array(o.Required("wires"), $"{path}.wires");
        if (wires.Count is < 2 or > 8)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.wires", "Expected 2 to 8 wires.");
        }

        for (var i = 0; i < wires.Count; i++)
        {
            if (wires[i].ValueKind != JsonValueKind.String || !WireCut.Colours.Contains(wires[i].GetString()))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.wires[{i}]", $"Use one of: {string.Join(", ", WireCut.Colours)}.");
            }
        }

        var order = ConfigChecks.IntList(o, "cutOrder", 0, wires.Count, 0, wires.Count - 1);
        if (order.Distinct().Count() != order.Count)
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.cutOrder", "Each wire can be cut only once.");
        }

        o.Finish();
    }

    /// <summary>Unfinished until at least one wire is to be cut.</summary>
    public IReadOnlyList<string> Missing(JsonElement config) =>
        config.GetProperty("cutOrder").GetArrayLength() == 0 ? ["cutOrder"] : [];
}

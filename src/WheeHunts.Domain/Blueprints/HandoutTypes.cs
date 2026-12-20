using System.Text.Json;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A setup block type that only exists in the <c>handout</c> section and is drawn from its config into a sheet for the
/// children (a chess diagram, a cipher message, a letter grid). It carries no player-facing content, and nothing about
/// it reaches a phone. <c>qr-pieces</c> predates this and is handled on its own because it points at a scene.
/// </summary>
public interface IHandoutType
{
    /// <summary>The block type name, as stored on the setup block.</summary>
    string Type { get; }

    /// <summary>Throws <see cref="Rules.RuleParseException"/> when the config has the wrong shape. An unfinished field is allowed.</summary>
    void Validate(JsonElement config, string path);

    /// <summary>The fields still empty, as paths relative to the block. A hunt lists each as to do; a blueprint may leave them.</summary>
    IReadOnlyList<string> Missing(JsonElement config);
}

public static class HandoutTypes
{
    public static IReadOnlyList<IHandoutType> All { get; } = [new ChessDiagram(), new CipherHandout(), new CoordinateGrid(), new LetterGrid(), new WireManual()];

    public static IHandoutType? Find(string type) => All.FirstOrDefault(h => h.Type == type);
}

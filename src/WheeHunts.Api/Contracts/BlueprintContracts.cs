using System.Text.Json;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Api.Contracts;

public sealed record BlueprintRequest(string Title, string? Description, string? Language);

public sealed record SceneRequest(string Title, string? Description, SceneMedium Medium, string? Place);

/// <summary><see cref="UnlockWhen"/> is a condition in the rules language; it needs <see cref="Enforced"/>.</summary>
public sealed record ConnectionRequest(Guid FromSceneId, Guid ToSceneId, bool Enforced, JsonElement? UnlockWhen = null);

/// <summary>
/// Replaces both settings of a connection: whether it is enforced and the condition that unlocks it. A request without
/// <see cref="UnlockWhen"/> removes the condition.
/// </summary>
public sealed record ConnectionEnforcedRequest(bool Enforced, JsonElement? UnlockWhen = null);

public sealed record StartSceneRequest(Guid SceneId);

/// <summary>
/// A Scene, as the author sees it. <see cref="Blocks"/> is the layout players see: an array of content blocks.
/// <see cref="SetupBlocks"/> is for the parent only (setup manual, run book, reset checklist).
/// </summary>
public sealed record SceneDto(
    Guid Id, string Title, string? Description, SceneMedium Medium, string? Place, JsonElement Blocks, JsonElement SetupBlocks)
{
    public static SceneDto From(Scene scene) =>
        new(scene.Id, scene.Title, scene.Description, scene.Medium, scene.Place, Raw(scene.BlocksJson), Raw(scene.SetupBlocksJson));

    internal static JsonElement Raw(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}

public sealed record ConnectionDto(Guid Id, Guid FromSceneId, Guid ToSceneId, bool Enforced, JsonElement? UnlockWhen)
{
    public static ConnectionDto From(Connection connection) =>
        new(
            connection.Id, connection.FromSceneId, connection.ToSceneId, connection.Enforced,
            connection.UnlockWhenJson is null ? null : SceneDto.Raw(connection.UnlockWhenJson));
}

/// <summary>What the validator found in a Blueprint or a Hunt. The editor words each code in the author's language.</summary>
public sealed record ValidationDto(IReadOnlyList<ValidationIssue> Issues);

public sealed record BlueprintSummaryDto(
    Guid Id, string Title, string? Description, string? Language, int SceneCount, DateTimeOffset UpdatedAt);

public sealed record BlueprintDto(
    Guid Id,
    string Title,
    string? Description,
    string? Language,
    Guid? StartSceneId,
    IReadOnlyList<SceneDto> Scenes,
    IReadOnlyList<ConnectionDto> Connections,
    JsonElement Characters,
    JsonElement Items,
    JsonElement Rules,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static BlueprintDto From(Blueprint blueprint) =>
        new(
            blueprint.Id,
            blueprint.Title,
            blueprint.Description,
            blueprint.Language,
            blueprint.StartSceneId,
            blueprint.Scenes.Select(SceneDto.From).ToList(),
            blueprint.Connections.Select(ConnectionDto.From).ToList(),
            SceneDto.Raw(blueprint.CharactersJson),
            SceneDto.Raw(blueprint.ItemsJson),
            SceneDto.Raw(blueprint.RulesJson),
            blueprint.CreatedAt,
            blueprint.UpdatedAt);
}

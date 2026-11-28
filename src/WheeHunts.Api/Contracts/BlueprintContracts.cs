using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Api.Contracts;

public sealed record BlueprintRequest(string Title, string? Description, string? Language);

public sealed record SceneRequest(string Title, string? Description, SceneMedium Medium, string? Place);

public sealed record ConnectionRequest(Guid FromSceneId, Guid ToSceneId, bool Enforced);

public sealed record ConnectionEnforcedRequest(bool Enforced);

public sealed record StartSceneRequest(Guid SceneId);

public sealed record SceneDto(Guid Id, string Title, string? Description, SceneMedium Medium, string? Place)
{
    public static SceneDto From(Scene scene) =>
        new(scene.Id, scene.Title, scene.Description, scene.Medium, scene.Place);
}

public sealed record ConnectionDto(Guid Id, Guid FromSceneId, Guid ToSceneId, bool Enforced)
{
    public static ConnectionDto From(Connection connection) =>
        new(connection.Id, connection.FromSceneId, connection.ToSceneId, connection.Enforced);
}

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
            blueprint.CreatedAt,
            blueprint.UpdatedAt);
}

using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;

namespace WheeHunts.Api.Contracts;

public sealed record BlueprintRequest(string Title, string? Description, string? Language);

/// <summary>
/// A new blueprint: empty, or (with <see cref="BlueprintId"/>, one the author may read: their own or a public one) starting
/// from a copy of it. The copy keeps nothing but the content and the details; it is private and has no link back to speak of.
/// </summary>
public sealed record NewBlueprintRequest(string Title, string? Description, string? Language, Guid? BlueprintId = null);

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
/// <see cref="SetupBlocks"/> is for the parent only (setup manual, run book, reset checklist, handouts to print).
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

/// <summary>A material or tool a blueprint needs. <see cref="Kind"/> is <c>material</c> or <c>tool</c>.</summary>
public sealed record MaterialRequirementDto(string Id, string Kind, int Quantity, bool Optional);

/// <summary>What a blueprint says about itself for someone choosing one. Every part is optional.</summary>
public sealed record BlueprintDetailsDto(
    int? AgeMin, int? AgeMax, int? PrepMinutes, bool Reusable, string? Yields, IReadOnlyList<MaterialRequirementDto> Materials)
{
    public static BlueprintDetailsDto? From(BlueprintDetails? details) =>
        details is null
            ? null
            : new BlueprintDetailsDto(
                details.AgeMin, details.AgeMax, details.PrepMinutes, details.Reusable, details.Yields,
                details.Materials.Select(m => new MaterialRequirementDto(m.MaterialId, m.Kind.ToString().ToLowerInvariant(), m.Quantity, m.Optional)).ToList());
}

/// <summary>A material the author says a blueprint needs. Whether it is a material or a tool comes from the catalogue.</summary>
public sealed record MaterialRequirementRequest(string Id, int Quantity = 1, bool Optional = false);

/// <summary>Replaces a blueprint's details. A request with nothing in it clears them.</summary>
public sealed record BlueprintDetailsRequest(
    int? AgeMin, int? AgeMax, int? PrepMinutes, bool Reusable, string? Yields, IReadOnlyList<MaterialRequirementRequest>? Materials);

public sealed record VisibilityRequest(bool IsPublic);

/// <summary>Merge one scene of a blueprint (<see cref="SceneId"/>) into a scene of the plan in the address.</summary>
public sealed record MergeSceneRequest(Guid BlueprintId, Guid SceneId);

/// <summary>The plan after the merge, and what the merge could not take along (kind, id and reason of each).</summary>
public sealed record MergeSceneResponse(PlanDto Plan, IReadOnlyList<LeftOutDto> LeftOut);

/// <summary>
/// A blueprint in a list. <see cref="IsPublic"/> ones are listed for every author; <see cref="Mine"/> says whether this author
/// may change it. <see cref="Details"/> is set when the author said something about it (age, preparation, materials).
/// </summary>
public sealed record BlueprintSummaryDto(
    Guid Id, string Title, string? Description, string? Language, int SceneCount, DateTimeOffset UpdatedAt,
    bool IsPublic = false, bool Mine = true, BlueprintDetailsDto? Details = null);

/// <summary>
/// A hunt or a blueprint as the author edits it: the same content either way. <see cref="Kind"/> is <c>hunt</c> or
/// <c>blueprint</c>. The members after <see cref="UpdatedAt"/> belong to one kind and are null for the other: a blueprint may
/// mark an entry and an exit scene, a hunt has its cards, its "new session" token and its session limit.
/// </summary>
public sealed record PlanDto(
    Guid Id,
    string Kind,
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
    DateTimeOffset UpdatedAt,
    Guid? EntrySceneId = null,
    Guid? ExitSceneId = null,
    IReadOnlyList<EntryPointDto>? EntryPoints = null,
    string? StartToken = null,
    int? MaxActiveSessions = null,
    bool IsPublic = false,
    bool Mine = true,
    BlueprintDetailsDto? Details = null)
{
    /// <summary>
    /// <paramref name="viewer"/> is who is asking, when it may be someone other than the owner (reading a public blueprint);
    /// everything that changes a plan is the owner's, so the default is the owner.
    /// </summary>
    public static PlanDto From(Plan plan, Guid? viewer = null)
    {
        var sceneTitles = plan.Scenes.ToDictionary(s => s.Id, s => s.Title);
        var blueprint = plan as Blueprint;
        var hunt = plan as Hunt;
        return new PlanDto(
            plan.Id,
            hunt is not null ? "hunt" : "blueprint",
            plan.Title,
            plan.Description,
            plan.Language,
            plan.StartSceneId,
            plan.Scenes.Select(SceneDto.From).ToList(),
            plan.Connections.Select(ConnectionDto.From).ToList(),
            SceneDto.Raw(plan.CharactersJson),
            SceneDto.Raw(plan.ItemsJson),
            SceneDto.Raw(plan.RulesJson),
            plan.CreatedAt,
            plan.UpdatedAt,
            blueprint?.EntrySceneId,
            blueprint?.ExitSceneId,
            hunt?.EntryPoints
                .Select(e => new EntryPointDto(e.Id, e.SceneId, sceneTitles.GetValueOrDefault(e.SceneId, ""), e.Token, e.Code))
                .OrderBy(e => e.SceneTitle, StringComparer.CurrentCulture)
                .ToList(),
            hunt?.StartToken,
            hunt?.MaxActiveSessions,
            blueprint?.IsPublic ?? false,
            viewer is null || viewer == plan.OwnerId,
            BlueprintDetailsDto.From(blueprint?.Details));
    }
}

public sealed record EntryAndExitRequest(Guid? EntrySceneId, Guid? ExitSceneId);

public sealed record LiftRequest(IReadOnlyList<Guid>? SceneIds, string Title, string? Description);

/// <summary>What a lift made, and what it had to leave behind (kind, id and reason of each), so the author can see.</summary>
public sealed record LiftResponse(PlanDto Blueprint, IReadOnlyList<LeftOutDto> LeftOut);

public sealed record LeftOutDto(string Kind, string Id, string Reason);

public sealed record AddBlueprintRequest(Guid BlueprintId);

/// <summary>
/// A fragment was added to a hunt. <see cref="Scenes"/> maps each scene of the blueprint to its copy in the hunt, and the
/// entry and exit scene (when the blueprint marked them) are the copies to connect to the rest of the hunt.
/// </summary>
public sealed record AddBlueprintResponse(
    PlanDto Hunt, IReadOnlyDictionary<Guid, Guid> Scenes, Guid? EntrySceneId, Guid? ExitSceneId);

public sealed record HuntSettingsRequest(int MaxActiveSessions);

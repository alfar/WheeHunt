using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;

namespace WheeHunts.Api.Contracts;

// ---- Parent (signed in) ----

public sealed record HuntRequest(Guid BlueprintId, string? Name);

/// <summary>One card to print: the token goes into the QR code or URL (design document section 7.4).</summary>
/// <summary><see cref="Code"/> is the short code to type when the QR will not scan, as stored (ABCDEFGH).</summary>
public sealed record EntryPointDto(Guid Id, Guid SceneId, string SceneTitle, string Token, string Code);

public sealed record HuntSummaryDto(Guid Id, Guid BlueprintId, string Name, int EntryPointCount, DateTimeOffset UpdatedAt);

/// <summary>
/// A picture slot of the plan and this Hunt's photo of it. <see cref="MediaId"/> is a private image of the parent: the
/// editor shows it through the address Media gives the signed-in owner, and it never reaches anyone else this way.
/// </summary>
public sealed record HuntSlotDto(string Slot, Guid? MediaId);

public sealed record HuntSlotRequest(Guid MediaId);

public sealed record HuntDto(
    Guid Id,
    Guid BlueprintId,
    string Name,
    IReadOnlyList<EntryPointDto> EntryPoints,
    IReadOnlyList<HuntSlotDto> Slots,
    IReadOnlyList<ValidationIssue> Issues,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HuntDto From(Hunt hunt, Blueprint blueprint)
    {
        var sceneTitles = blueprint.Scenes.ToDictionary(s => s.Id, s => s.Title);
        var photos = hunt.SlotPhotos;
        return new(
            hunt.Id,
            hunt.BlueprintId,
            hunt.Name,
            hunt.EntryPoints
                .Select(e => new EntryPointDto(e.Id, e.SceneId, sceneTitles.GetValueOrDefault(e.SceneId, ""), e.Token, e.Code))
                .OrderBy(e => e.SceneTitle, StringComparer.CurrentCulture)
                .ToList(),
            blueprint.SlotIds().Select(slot => new HuntSlotDto(slot, photos.TryGetValue(slot, out var photo) ? photo : null)).ToList(),
            HuntValidator.Validate(hunt, blueprint),
            hunt.CreatedAt,
            hunt.UpdatedAt);
    }
}

/// <summary>A play-through as the parent sees it: the code to read out, and how many phones joined.</summary>
public sealed record SessionDto(
    Guid Id, Guid HuntId, string JoinCode, SessionStatus Status, int DeviceCount, DateTimeOffset CreatedAt, DateTimeOffset? EndedAt)
{
    public static SessionDto From(Session session) =>
        new(session.Id, session.HuntId, session.JoinCode, session.Status, session.Devices.Count, session.CreatedAt, session.EndedAt);
}

// ---- Player (anonymous device) ----

public sealed record JoinRequest(string JoinCode);

public sealed record JoinResponse(string DeviceToken, PlayerView View);

public sealed record ChooseCharacterRequest(string CharacterId);

public sealed record OpenSceneRequest(string Token);

public sealed record AttemptRequest(JsonElement Input);

public sealed record ItemRequest(string Item, int? Count);

public sealed record UseItemRequest(string Item, string? PuzzleId, string? SceneId);

/// <summary>
/// The answer to a player action: the fresh view, so the phone never has to guess, plus the outcome of an
/// attempt (<c>status</c> is "solved", "wrong" or "progress", <c>feedback</c> a stable code).
/// </summary>
public sealed record ActionResponse(PlayerView View, AttemptResultDto? Attempt = null);

public sealed record AttemptResultDto(string Status, string? Feedback);

using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;

namespace WheeHunts.Api.Contracts;

// ---- Parent (signed in) ----

/// <summary>
/// A new hunt: blank, or (with <see cref="BlueprintId"/>, one the author may read: their own or a public one) starting from a copy of a blueprint.
/// </summary>
public sealed record HuntRequest(string Title, string? Description, string? Language, Guid? BlueprintId = null);

/// <summary>One card to print: the token goes into the QR code or URL (design document section 7.4).</summary>
/// <summary><see cref="Code"/> is the short code to type when the QR will not scan, as stored (ABCDEFGH).</summary>
public sealed record EntryPointDto(Guid Id, Guid SceneId, string SceneTitle, string Token, string Code);

public sealed record HuntSummaryDto(
    Guid Id, string Title, int SceneCount, int EntryPointCount, int ActiveSessionCount, DateTimeOffset UpdatedAt);

/// <summary>A play-through as the parent sees it: the code to read out, and how many phones joined.</summary>
public sealed record SessionDto(
    Guid Id, Guid HuntId, string JoinCode, SessionStatus Status, int DeviceCount, DateTimeOffset CreatedAt, DateTimeOffset? EndedAt)
{
    public static SessionDto From(Session session) =>
        new(session.Id, session.HuntId, session.JoinCode, session.Status, session.Devices.Count, session.CreatedAt, session.EndedAt);
}

// ---- Player (anonymous device) ----

public sealed record JoinRequest(string JoinCode);

/// <summary>The secret from a hunt's "new session" QR code.</summary>
public sealed record StartRequest(string Token);

/// <summary>Whether a start code belongs to the hunt the asking phone is playing.</summary>
public sealed record StartMatchResponse(bool SameHunt);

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

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Domain.Hunts;

/// <summary>
/// A QR code or URL that opens one Scene. The token is unguessable (128 random bits) and belongs to the
/// Hunt, not to a play-through, so a printed card keeps working after the hunt is reset.
/// </summary>
public sealed class EntryPoint
{
    // Required by EF Core.
    private EntryPoint() { }

    internal EntryPoint(Guid id, Guid sceneId, string token, string code)
    {
        Id = id;
        SceneId = sceneId;
        Token = token;
        Code = code;
    }

    public Guid Id { get; private set; }

    public Guid SceneId { get; private set; }

    public string Token { get; private set; } = null!;

    /// <summary>
    /// A short code to type when the QR will not scan (printed on the card and on fragment sheets). Unique
    /// within the Hunt only, and only usable by a phone that has joined a game on that Hunt.
    /// </summary>
    public string Code { get; private set; } = null!;
}

public static class EntryTokens
{
    /// <summary>A new URL-safe random token (22 characters).</summary>
    public static string Generate() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));
}

public static class EntryCodes
{
    public const int Length = 8;

    /// <summary>No 0/O, 1/I/L, so a code read off paper cannot be mistyped.</summary>
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <summary>What a person typed, reduced to the form stored: upper case, without spaces or dashes.</summary>
    public static string Normalise(string? typed) =>
        string.Concat((typed ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();

    /// <summary>The code as printed, in two groups of four: ABCD-EFGH.</summary>
    public static string Format(string code) => code.Length == Length ? $"{code[..4]}-{code[4..]}" : code;
}

/// <summary>
/// One physical realisation of a Blueprint in a particular home (design document section 3.1). It holds the
/// entry points to print and hide. Places, photos and Secret values arrive in later phases. Private to the parent.
/// </summary>
public sealed class Hunt
{
    public const int MaxNameLength = 200;

    private readonly List<EntryPoint> _entryPoints = [];

    // Required by EF Core.
    private Hunt() { }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid BlueprintId { get; private set; }

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<EntryPoint> EntryPoints => _entryPoints;

    /// <summary>
    /// The photo of each slot the Blueprint uses, as JSON: <c>{ "screwdriver": { "mediaId": "..." } }</c>. The photos
    /// are private assets of the Hunt's owner. Each one is written as an object with a <c>mediaId</c>, like every other
    /// reference to an upload, so the search for images that are still used finds them. Stored as jsonb.
    /// </summary>
    public string SlotsJson { get; private set; } = "{}";

    /// <summary>The photo (a Media asset id) by slot id.</summary>
    public IReadOnlyDictionary<string, Guid> SlotPhotos
    {
        get
        {
            using var doc = JsonDocument.Parse(SlotsJson);
            return doc.RootElement.EnumerateObject().ToDictionary(
                p => p.Name, p => Guid.ParseExact(p.Value.GetProperty("mediaId").GetString()!, "D"), StringComparer.Ordinal);
        }
    }

    /// <summary>
    /// Sets the photo of a slot the Blueprint uses. The host has already checked that the asset is a private image of
    /// the owner (the domain does not know Media). An unknown slot is refused and changes nothing.
    /// </summary>
    public void SetSlotPhoto(Blueprint blueprint, string slot, Guid mediaId, DateTimeOffset now)
    {
        RequireSlot(blueprint, slot);
        if (mediaId == Guid.Empty)
        {
            throw new DomainException("hunt.slot.photo-unavailable", "That photo does not exist or is not yours.");
        }

        WriteSlots(SlotPhotos.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), slots => slots[slot] = mediaId, now);
    }

    /// <summary>Takes a slot's photo away (the Blueprint must still use the slot). Nothing happens when it has none.</summary>
    public void ClearSlotPhoto(Blueprint blueprint, string slot, DateTimeOffset now)
    {
        RequireSlot(blueprint, slot);
        if (SlotPhotos.ContainsKey(slot))
        {
            WriteSlots(SlotPhotos.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), slots => slots.Remove(slot), now);
        }
    }

    private static void RequireSlot(Blueprint blueprint, string slot)
    {
        if (!blueprint.SlotIds().Contains(slot))
        {
            throw new DomainException("hunt.slot.unknown", "This plan has no such picture slot.", kind: DomainErrorKind.NotFound);
        }
    }

    private void WriteSlots(Dictionary<string, Guid> slots, Action<Dictionary<string, Guid>> change, DateTimeOffset now)
    {
        change(slots);
        SlotsJson = new JsonObject(slots
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, (JsonNode?)new JsonObject { ["mediaId"] = p.Value.ToString() })))
            .ToJsonString();
        UpdatedAt = now;
    }

    /// <summary>Creates a Hunt for the Blueprint's owner, with an entry point for every Scene.</summary>
    public static Hunt Create(Blueprint blueprint, string? name, DateTimeOffset now)
    {
        var hunt = new Hunt
        {
            Id = Guid.CreateVersion7(),
            OwnerId = blueprint.OwnerId,
            BlueprintId = blueprint.Id,
            Name = Guard.Optional(name, MaxNameLength, "hunt.name") ?? Truncate(blueprint.Title),
            CreatedAt = now,
            UpdatedAt = now,
        };

        if (blueprint.Scenes.Count == 0)
        {
            throw new DomainException("hunt.blueprint.empty", "A hunt needs a blueprint with at least one scene.");
        }

        hunt.SyncEntryPoints(blueprint, now);
        return hunt;
    }

    /// <summary>
    /// Adds an entry point for each Scene that lacks one and drops the ones whose Scene is gone. Existing
    /// tokens never change, so cards already printed stay valid. Returns whether anything changed.
    /// </summary>
    public bool SyncEntryPoints(Blueprint blueprint, DateTimeOffset now)
    {
        var sceneIds = blueprint.Scenes.Select(s => s.Id).ToHashSet();
        var removed = _entryPoints.RemoveAll(e => !sceneIds.Contains(e.SceneId));

        var added = 0;
        foreach (var scene in blueprint.Scenes.Where(s => _entryPoints.All(e => e.SceneId != s.Id)))
        {
            string code;
            do
            {
                code = EntryCodes.Generate();
            }
            while (_entryPoints.Any(e => e.Code == code));

            _entryPoints.Add(new EntryPoint(Guid.CreateVersion7(), scene.Id, EntryTokens.Generate(), code));
            added++;
        }

        // A photo of a slot the Blueprint no longer uses is a private picture nobody needs: let it go, so it can be swept.
        var used = blueprint.SlotIds().ToHashSet(StringComparer.Ordinal);
        var photos = SlotPhotos.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var stale = photos.Keys.Where(slot => !used.Contains(slot)).ToList();
        if (stale.Count > 0)
        {
            WriteSlots(photos, slots => stale.ForEach(s => slots.Remove(s)), now);
        }

        if (removed + added > 0)
        {
            UpdatedAt = now;
        }

        return removed + added + stale.Count > 0;
    }

    public EntryPoint? FindEntryPoint(string token) => _entryPoints.FirstOrDefault(e => e.Token == token);

    private static string Truncate(string title) => title.Length <= MaxNameLength ? title : title[..MaxNameLength];
}

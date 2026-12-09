using System.Buffers.Text;
using System.Security.Cryptography;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;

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
/// The game an author builds and plays at home (design document section 3.1). It is a <see cref="Plan"/> (scenes,
/// roles, items, rules) plus the entry points to print and hide. It may hold private photos and may be saved
/// unfinished; the <see cref="PlanValidator"/> lists what is still to do before it can be played. Private to the parent.
/// </summary>
public sealed class Hunt : Plan
{
    private readonly List<EntryPoint> _entryPoints = [];

    // Required by EF Core.
    private Hunt() { }

    private Hunt(Guid id, Guid ownerId, DateTimeOffset now)
        : base(id, ownerId, now)
    {
    }

    public const int DefaultMaxActiveSessions = 5;
    public const int MaxActiveSessionsLimit = 50;

    public IReadOnlyList<EntryPoint> EntryPoints => _entryPoints;

    /// <summary>
    /// The secret in the "new session" QR code (128 random bits, like an entry point's token). Scanning it creates a game on
    /// this hunt and lands in the start scene, so it is printed once and works for every play-through. Whoever holds it can
    /// start games, which is why <see cref="MaxActiveSessions"/> exists and why the code can be replaced.
    /// </summary>
    public string StartToken { get; private set; } = EntryTokens.Generate();

    /// <summary>How many games may be running at once when they are started from the QR code.</summary>
    public int MaxActiveSessions { get; private set; } = DefaultMaxActiveSessions;

    /// <summary>Creates an empty Hunt for its owner. Scenes arrive through the plan's own methods.</summary>
    public static Hunt Create(Guid ownerId, string title, string? description, string? language, DateTimeOffset now)
    {
        var hunt = new Hunt(Guid.CreateVersion7(), ownerId, now);
        hunt.SetDetails(title, description, language);
        return hunt;
    }

    /// <summary>
    /// Replaces the start token, so a printed "new session" code that has leaked or been scanned too often stops working.
    /// Entry points (the scene cards) are not affected.
    /// </summary>
    public void RegenerateStartToken(DateTimeOffset now)
    {
        StartToken = EntryTokens.Generate();
        Touch(now);
    }

    public void SetMaxActiveSessions(int max, DateTimeOffset now)
    {
        if (max < 1 || max > MaxActiveSessionsLimit)
        {
            throw new DomainException(
                "hunt.sessions.max",
                $"The number of games at once must be from 1 to {MaxActiveSessionsLimit}.",
                new Dictionary<string, object?> { ["min"] = 1, ["max"] = MaxActiveSessionsLimit });
        }

        MaxActiveSessions = max;
        Touch(now);
    }

    /// <summary>
    /// Starts a game for someone who scanned the "new session" code (design document 3.7). Unlike the author's own test
    /// run, which is always allowed, this is refused while the hunt still has things to do (an empty image, a code word with
    /// no answer: <c>play.start.incomplete</c>) and while <see cref="MaxActiveSessions"/> games are already running
    /// (<c>play.start.limit</c>). The caller says how many are running, because the hunt does not hold its sessions.
    /// </summary>
    public Session StartFromCode(int activeSessions, string joinCode, DateTimeOffset now)
    {
        var todo = PlanValidator.Validate(this).Count(i => i.Code.StartsWith("hunt.", StringComparison.Ordinal));
        if (todo > 0)
        {
            throw new DomainException(
                "play.start.incomplete",
                "This hunt is not finished yet.",
                new Dictionary<string, object?> { ["count"] = todo },
                DomainErrorKind.Conflict);
        }

        if (activeSessions >= MaxActiveSessions)
        {
            throw new DomainException(
                "play.start.limit",
                "This hunt already has the most games it allows at once.",
                new Dictionary<string, object?> { ["max"] = MaxActiveSessions },
                DomainErrorKind.Conflict);
        }

        return Session.Start(this, joinCode, now);
    }

    /// <summary>
    /// Adds an entry point for each Scene that lacks one and drops the ones whose Scene is gone. Existing
    /// tokens never change, so cards already printed stay valid. Returns whether anything changed.
    /// </summary>
    public bool SyncEntryPoints(DateTimeOffset now)
    {
        var sceneIds = Scenes.Select(s => s.Id).ToHashSet();
        var removed = _entryPoints.RemoveAll(e => !sceneIds.Contains(e.SceneId));

        var added = 0;
        foreach (var scene in Scenes.Where(s => _entryPoints.All(e => e.SceneId != s.Id)))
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

        if (removed + added > 0)
        {
            Touch(now);
        }

        return removed + added > 0;
    }

    public EntryPoint? FindEntryPoint(string token) => _entryPoints.FirstOrDefault(e => e.Token == token);
}

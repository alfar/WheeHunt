using System.Security.Cryptography;
using System.Text.Json;
using Media.Domain.Services;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WheeHunts.Api.Attachments;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Rules;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

/// <summary>
/// What a phone does during a game. There is no login: a phone joins with the code the parent reads out and is
/// handed a random device token, which it sends as <c>Authorization: Device &lt;token&gt;</c>. Only a hash of the
/// token is stored. Everything the server decides is returned as the phone's fresh view, so the phone never has
/// to guess what happened.
/// </summary>
public static class PlayEndpoints
{
    public const string JoinRateLimitPolicy = "play-join";

    private const string Scheme = "Device ";
    // A loser of a concurrent write retries on the fresh state. With N phones acting at the very same moment the
    // last one may need N rounds; a family has a handful of phones, so this leaves a comfortable margin.
    private const int Attempts = 8;

    public static IEndpointRouteBuilder MapPlayEndpoints(this IEndpointRouteBuilder app)
    {
        var play = app.MapGroup("/api/play");

        play.MapPost("/join", Join).RequireRateLimiting(JoinRateLimitPolicy);
        play.MapPost("/start", Start).RequireRateLimiting(JoinRateLimitPolicy);
        play.MapPost("/start/match", StartMatches).RequireRateLimiting(JoinRateLimitPolicy);
        play.MapGet("/session", GetView);
        play.MapPut("/character", ChooseCharacter);
        play.MapPost("/open", OpenScene);
        play.MapPost("/puzzles/{blockId}/attempt", AttemptPuzzle);
        play.MapPost("/items/take", Take);
        play.MapPost("/items/drop", Drop);
        play.MapPost("/items/use", UseItem);

        return app;
    }

    private static async Task<IResult> Join(
        JoinRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var code = JoinCodes.Normalise(request.JoinCode);
        var session = await db.Sessions.Include(s => s.Devices)
            .FirstOrDefaultAsync(s => s.JoinCode == code && s.Status == SessionStatus.Active, ct);

        // A wrong code and an ended game look the same, so codes cannot be probed for what they used to be.
        if (session is null)
        {
            throw new DomainException("play.join.invalid", "There is no running game with that code.", kind: DomainErrorKind.NotFound);
        }

        // Joining lands in the start scene (one scan to play), as starting does.
        var token = DeviceTokens.Generate();
        var now = clock.GetUtcNow();
        var device = session.Arrive(DeviceTokens.Hash(token), now);
        await db.SaveChangesAsync(ct);

        var view = session.View(device, now);
        await PlayerViewMedia.ResolveAsync(view, http.RequestServices.GetRequiredService<IMediaService>(), ct);
        return Results.Ok(new JoinResponse(token, view));
    }

    /// <summary>
    /// A phone scanned a hunt's "new session" code. This starts a game on the hunt and puts the phone in its start scene,
    /// without the parent doing anything. Because anyone holding the code can do it, it is rate limited like joining, refused
    /// while the hunt is unfinished (<c>play.start.incomplete</c>) and while the hunt already has as many games running as it
    /// allows (<c>play.start.limit</c>). A game nobody has touched for a long while is not counted: it is about to be ended.
    /// An unknown code and a code that was replaced look the same.
    /// </summary>
    private static async Task<IResult> Start(
        StartRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, IConfiguration configuration,
        CancellationToken ct)
    {
        var secret = (request.Token ?? "").Trim();
        var hunt = secret.Length is 0 or > 64
            ? null
            : await db.Hunts.AsNoTracking().Include(h => h.Scenes).Include(h => h.Connections)
                .FirstOrDefaultAsync(h => h.StartToken == secret, ct);
        if (hunt is null)
        {
            throw new DomainException("play.start.invalid", "That code does not start a game.", kind: DomainErrorKind.NotFound);
        }

        var now = clock.GetUtcNow();
        var cutoff = now - IdleSessionSweeper.IdleTimeout(configuration);
        var running = await db.Sessions.CountAsync(
            s => s.HuntId == hunt.Id && s.Status == SessionStatus.Active && s.LastActivityAt > cutoff, ct);

        var token = DeviceTokens.Generate();
        Device? device = null;
        var session = await SessionStarter.SaveAsync(db, code =>
        {
            var started = hunt.StartFromCode(running, code, now);
            device = started.Arrive(DeviceTokens.Hash(token), now);
            return started;
        }, ct);

        var view = session.View(device!, now);
        await PlayerViewMedia.ResolveAsync(view, http.RequestServices.GetRequiredService<IMediaService>(), ct);
        return Results.Ok(new JoinResponse(token, view));
    }

    /// <summary>
    /// Asks whether a hunt's "new session" code belongs to the hunt this phone is already playing, so a phone that scans it again
    /// can be offered "continue" (only then). It needs the phone's own device token, starts nothing, and says only yes or no:
    /// an unknown, replaced or other hunt's code all answer no, so it cannot be used to find out which hunt a code belongs to.
    /// </summary>
    private static async Task<IResult> StartMatches(
        StartRequest request, HttpContext http, WheeHuntsDbContext db, CancellationToken ct)
    {
        if (DeviceHash(http.Request) is not { } hash) return Results.Unauthorized();

        var session = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(s => s.Devices.Any(d => d.TokenHash == hash), ct);
        if (session is null) return Results.Unauthorized();

        var secret = (request.Token ?? "").Trim();
        var same = secret.Length is > 0 and <= 64
            && await db.Hunts.AsNoTracking().AnyAsync(h => h.Id == session.HuntId && h.StartToken == secret, ct);
        return Results.Ok(new StartMatchResponse(same));
    }

    /// <summary>
    /// The poll. The ETag is a hash of the body itself, so it stays correct for things that change with the
    /// clock (a cooldown, a date window), not only when the game changes; an unchanged view costs a 304.
    /// </summary>
    private static async Task<IResult> GetView(
        HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (DeviceHash(http.Request) is not { } hash) return Results.Unauthorized();

        var session = await LoadByDevice(db.Sessions.AsNoTracking(), hash, ct);
        if (session is null) return Results.Unauthorized();

        var view = session.View(session.Devices.Single(d => d.TokenHash == hash), clock.GetUtcNow());
        await PlayerViewMedia.ResolveAsync(view, http.RequestServices.GetRequiredService<IMediaService>(), ct);

        var options = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        var body = JsonSerializer.SerializeToUtf8Bytes(view, options);
        var etag = $"\"{Convert.ToHexString(SHA256.HashData(body))[..32]}\"";

        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = "no-cache"; // always revalidate; the ETag makes that cheap

        var sent = http.Request.Headers.IfNoneMatch.ToString().Split(',').Select(t => t.Trim().Replace("W/", ""));
        return sent.Contains(etag) ? Results.StatusCode(StatusCodes.Status304NotModified) : Results.Bytes(body, "application/json");
    }

    private static Task<IResult> ChooseCharacter(
        ChooseCharacterRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
        Act(http, db, clock, ct, (session, device, now) =>
        {
            // Choosing a role in the start scene also enters it as that role (and counts as activity).
            session.ChooseCharacter(device, request.CharacterId, now);
            return null;
        });

    /// <summary>A phone scanned a card. The token must belong to this game's Hunt.</summary>
    private static async Task<IResult> OpenScene(
        OpenSceneRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        // What arrives is either the token from a scanned QR or the short code typed from a card. A code is only
        // unique within its Hunt, so every candidate is loaded and the one in this game's Hunt is picked below.
        var token = (request.Token ?? "").Trim();
        var code = EntryCodes.Normalise(token);
        var candidates = token.Length is 0 or > 64
            ? []
            : await db.Set<EntryPoint>().AsNoTracking()
                .Where(e => e.Token == token || e.Code == code)
                .Select(e => new { e.SceneId, HuntId = EF.Property<Guid>(e, "HuntId") })
                .ToListAsync(ct);

        return await Act(http, db, clock, ct, (session, device, now) =>
        {
            // A card from another hunt is the same as no card at all.
            var entry = candidates.FirstOrDefault(e => e.HuntId == session.HuntId);
            if (entry is null)
            {
                throw new DomainException("play.entry.unknown", "That code does not belong to this game.", kind: DomainErrorKind.NotFound);
            }

            session.OpenScene(device, entry.SceneId.ToString(), now);
            return null;
        });
    }

    private static Task<IResult> AttemptPuzzle(
        string blockId, AttemptRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
        Act(http, db, clock, ct, (session, device, now) =>
        {
            var outcome = session.Attempt(device, blockId, request.Input, now);
            return new AttemptResultDto(outcome.Status.ToString().ToLowerInvariant(), outcome.Feedback);
        });

    private static Task<IResult> Take(
        ItemRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
        Act(http, db, clock, ct, (session, device, _) =>
        {
            session.Take(device, request.Item, request.Count ?? 1);
            return null;
        });

    private static Task<IResult> Drop(
        ItemRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
        Act(http, db, clock, ct, (session, device, _) =>
        {
            session.Drop(device, request.Item, request.Count ?? 1);
            return null;
        });

    private static Task<IResult> UseItem(
        UseItemRequest request, HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
        Act(http, db, clock, ct, (session, device, now) =>
        {
            if ((request.PuzzleId is null) == (request.SceneId is null))
            {
                throw new DomainException("play.attempt.invalid", "Say what the item is used on: a puzzleId or a sceneId.");
            }

            var target = request.PuzzleId is not null
                ? new UseTarget(UseTargetKind.Puzzle, request.PuzzleId)
                : new UseTarget(UseTargetKind.Scene, request.SceneId!);
            session.UseItem(device, request.Item, target, now);
            return null;
        });

    // ---- Shared machinery ----

    /// <summary>
    /// Runs one player action against the latest saved game. If another phone changed the game between our read
    /// and our write, the database refuses the write (the session version is a concurrency token) and we simply
    /// start over on the fresh state: the action is decided on the server, so it can be replayed safely.
    /// </summary>
    private static async Task<IResult> Act(
        HttpContext http, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct,
        Func<Session, Device, DateTimeOffset, AttemptResultDto?> action)
    {
        if (DeviceHash(http.Request) is not { } hash) return Results.Unauthorized();

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var session = await LoadByDevice(db.Sessions, hash, ct);
            if (session is null) return Results.Unauthorized();

            var device = session.Devices.Single(d => d.TokenHash == hash);
            var now = clock.GetUtcNow();
            var result = action(session, device, now);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                continue;
            }

            var view = session.View(device, now);
            await PlayerViewMedia.ResolveAsync(view, http.RequestServices.GetRequiredService<IMediaService>(), ct);
            return Results.Ok(new ActionResponse(view, result));
        }

        throw new DomainException("play.conflict", "The game was busy. Try again.", kind: DomainErrorKind.Conflict);
    }

    private static Task<Session?> LoadByDevice(IQueryable<Session> sessions, string hash, CancellationToken ct) =>
        sessions.Include(s => s.Devices).FirstOrDefaultAsync(s => s.Devices.Any(d => d.TokenHash == hash), ct);

    /// <summary>The hash of the device token in <c>Authorization: Device &lt;token&gt;</c>, or null when there is none.</summary>
    private static string? DeviceHash(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)) return null;

        var token = header[Scheme.Length..].Trim();
        return token.Length is >= 16 and <= 200 ? DeviceTokens.Hash(token) : null;
    }
}

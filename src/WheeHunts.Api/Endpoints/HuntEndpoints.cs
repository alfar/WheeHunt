using System.Security.Claims;
using Media.Domain.Services;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api.Auth;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

/// <summary>
/// What a parent does with a Hunt: edit it (the content endpoints are shared with blueprints, see <see cref="PlanEndpoints"/>),
/// lift scenes out of it into a Blueprint, add a Blueprint to it, print its cards and the "new session" code, and run
/// Sessions on it. Everything here needs a signed-in author and only ever touches their own data.
/// </summary>
public static class HuntEndpoints
{
    public const string Path = "/api/hunts";

    private const int ConcurrencyAttempts = 3;

    public static IEndpointRouteBuilder MapHuntEndpoints(this IEndpointRouteBuilder app)
    {
        var hunts = app.MapGroup(Path).RequireAuthorization();
        hunts.MapGet("/", List);
        hunts.MapPost("/", Create);
        hunts.MapContent<Hunt>(Path);
        hunts.MapPost("/{id:guid}/entry-points", SyncEntryPoints);
        hunts.MapPost("/{id:guid}/start-token/regenerate", RegenerateStartToken);
        hunts.MapPut("/{id:guid}/settings", SetSettings);
        hunts.MapPost("/{id:guid}/lift", Lift);
        hunts.MapPost("/{id:guid}/blueprints", AddBlueprint);
        hunts.MapPost("/{id:guid}/sessions", StartSession);
        hunts.MapGet("/{id:guid}/sessions", ListSessions);

        var sessions = app.MapGroup("/api/sessions").RequireAuthorization();
        sessions.MapGet("/{id:guid}", GetSession);
        sessions.MapPost("/{id:guid}/end", EndSession);

        return app;
    }

    private static async Task<IResult> List(ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var items = await db.Hunts
            .AsNoTracking()
            .Where(h => h.OwnerId == owner)
            .OrderByDescending(h => h.UpdatedAt)
            .Select(h => new HuntSummaryDto(
                h.Id, h.Title, h.Scenes.Count, h.EntryPoints.Count,
                db.Sessions.Count(s => s.HuntId == h.Id && s.Status == SessionStatus.Active), h.UpdatedAt))
            .ToListAsync(ct);
        return Results.Ok(items);
    }

    /// <summary>A new hunt: blank, or starting from a copy of one the author may read (their own or a public one).</summary>
    private static async Task<IResult> Create(
        HuntRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hunt = Hunt.Create(user.GetAuthorId(), request.Title, request.Description, request.Language, now);
        if (request.BlueprintId is { } blueprintId)
        {
            hunt.AddFragment(await LoadBlueprint(db, blueprintId, user, ct), now);
            hunt.SyncEntryPoints(now);
        }

        db.Hunts.Add(hunt);
        await db.SaveChangesAsync(ct);
        return Results.Created($"{Path}/{hunt.Id}", PlanDto.From(hunt));
    }

    /// <summary>
    /// Brings the cards up to date: new scenes get a card, deleted scenes lose theirs, and the tokens of cards that
    /// already exist never change. Scenes get their card as they are made, so this only repairs; it is safe to repeat.
    /// </summary>
    private static async Task<IResult> SyncEntryPoints(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var hunt = await PlanEndpoints.Load<Hunt>(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        hunt.SyncEntryPoints(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(hunt));
    }

    /// <summary>
    /// Replaces the secret in the "new session" code, so a code that leaked or was scanned too often stops working. The
    /// scene cards are not affected; the new code has to be printed again.
    /// </summary>
    private static async Task<IResult> RegenerateStartToken(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var hunt = await PlanEndpoints.Load<Hunt>(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        hunt.RegenerateStartToken(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(hunt));
    }

    private static async Task<IResult> SetSettings(
        Guid id, HuntSettingsRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var hunt = await PlanEndpoints.Load<Hunt>(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        hunt.SetMaxActiveSessions(request.MaxActiveSessions, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(hunt));
    }

    /// <summary>
    /// Copies some scenes of the hunt, with what they need, into a new Blueprint. A private photo never goes along: it is
    /// cleared to an empty image. What the lift could not take (rules that reach outside the selection) comes back as a list.
    /// </summary>
    private static async Task<IResult> Lift(
        Guid id, LiftRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, IMediaService media,
        TimeProvider clock, CancellationToken ct)
    {
        var hunt = await PlanEndpoints.Load<Hunt>(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        var selection = PlanFragments.Select(hunt, request.SceneIds ?? []);
        var publicMedia = await media.FilterPublicAsync(selection.MediaIds, ct);
        var lifted = selection.ToBlueprint(request.Title, request.Description, publicMedia, clock.GetUtcNow());

        db.Blueprints.Add(lifted.Blueprint);
        await db.SaveChangesAsync(ct);
        return Results.Created(
            $"{BlueprintEndpoints.Path}/{lifted.Blueprint.Id}",
            new LiftResponse(PlanDto.From(lifted.Blueprint), lifted.LeftOut.Select(l => new LeftOutDto(l.Kind, l.Id, l.Reason)).ToList()));
    }

    /// <summary>Adds a copy of one the author may read (their own or a public one) to the hunt. The same blueprint can be added again.</summary>
    private static async Task<IResult> AddBlueprint(
        Guid id, AddBlueprintRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var hunt = await PlanEndpoints.Load<Hunt>(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        var blueprint = await LoadBlueprint(db, request.BlueprintId, user, ct);
        var now = clock.GetUtcNow();
        var added = hunt.AddFragment(blueprint, now);
        hunt.SyncEntryPoints(now);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new AddBlueprintResponse(PlanDto.From(hunt), added.Scenes, added.EntrySceneId, added.ExitSceneId));
    }

    /// <summary>
    /// Starts a play-through on the author's own say-so (the editor's "test run" and the join code shown on screen). Unlike
    /// a game started from the "new session" code, this is allowed while the hunt is unfinished and is never refused by the limit
    /// (it still counts toward it for the phones that scan the code).
    /// The hunt is frozen into the session: later edits do not affect this game.
    /// </summary>
    private static async Task<IResult> StartSession(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var hunt = await db.Hunts.AsNoTracking()
            .Include(h => h.Scenes).Include(h => h.Connections)
            .FirstOrDefaultAsync(h => h.Id == id && h.OwnerId == owner, ct);
        if (hunt is null) return Results.NotFound();

        var session = await SessionStarter.SaveAsync(db, code => Session.Start(hunt, code, clock.GetUtcNow()), ct);
        return Results.Created($"/api/sessions/{session.Id}", SessionDto.From(session));
    }

    private static async Task<IResult> ListSessions(Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var items = await db.Sessions
            .AsNoTracking()
            .Where(s => s.HuntId == id && s.OwnerId == owner)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SessionDto(s.Id, s.HuntId, s.JoinCode, s.Status, s.Devices.Count, s.CreatedAt, s.EndedAt))
            .ToListAsync(ct);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetSession(Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var item = await db.Sessions
            .AsNoTracking()
            .Where(s => s.Id == id && s.OwnerId == owner)
            .Select(s => new SessionDto(s.Id, s.HuntId, s.JoinCode, s.Status, s.Devices.Count, s.CreatedAt, s.EndedAt))
            .FirstOrDefaultAsync(ct);
        return item is null ? Results.NotFound() : Results.Ok(item);
    }

    /// <summary>Ends a play-through. Phones can still look at it, but nothing can be done in it any more.</summary>
    private static async Task<IResult> EndSession(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        for (var attempt = 0; attempt < ConcurrencyAttempts; attempt++)
        {
            var session = await db.Sessions.Include(s => s.Devices).FirstOrDefaultAsync(s => s.Id == id && s.OwnerId == owner, ct);
            if (session is null) return Results.NotFound();

            session.End(clock.GetUtcNow());
            try
            {
                await db.SaveChangesAsync(ct);
                return Results.Ok(SessionDto.From(session));
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear(); // a phone acted at the same moment: look again and retry
            }
        }

        throw new DomainException("play.conflict", "The game was busy. Try again.", kind: DomainErrorKind.Conflict);
    }

    /// <summary>The author's own blueprint. Someone else's, or none, is "not found" (so ids cannot be probed).</summary>
    private static async Task<Blueprint> LoadBlueprint(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct) =>
        await BlueprintEndpoints.LoadReadable(db, id, user, ct)
        ?? throw new DomainException("blueprint.not-found", "There is no such blueprint.", kind: DomainErrorKind.NotFound);
}

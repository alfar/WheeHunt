using System.Security.Claims;
using Media.Domain.Assets;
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
/// What a parent does with a Blueprint: turn it into a Hunt (the cards to print), then start Sessions on it
/// (a play-through with a join code). Everything here needs a signed-in author and only ever touches their own data.
/// </summary>
public static class HuntEndpoints
{
    private const int JoinCodeAttempts = 5;
    private const int ConcurrencyAttempts = 3;

    public static IEndpointRouteBuilder MapHuntEndpoints(this IEndpointRouteBuilder app)
    {
        var hunts = app.MapGroup("/api/hunts").RequireAuthorization();
        hunts.MapGet("/", List);
        hunts.MapPost("/", Create);
        hunts.MapGet("/{id:guid}", Get);
        hunts.MapDelete("/{id:guid}", Delete);
        hunts.MapPost("/{id:guid}/entry-points", SyncEntryPoints);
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
            .Select(h => new HuntSummaryDto(h.Id, h.Title, h.EntryPoints.Count, h.UpdatedAt))
            .ToListAsync(ct);
        return Results.Ok(items);
    }

    private static async Task<IResult> Create(
        HuntRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var hunt = Hunt.Create(user.GetAuthorId(), request.Title, request.Description, request.Language, clock.GetUtcNow());
        db.Hunts.Add(hunt);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/hunts/{hunt.Id}", HuntDto.From(hunt));
    }

    private static async Task<IResult> Get(Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var hunt = await LoadHunt(db, id, user, ct);
        return hunt is null ? Results.NotFound() : Results.Ok(HuntDto.From(hunt));
    }

    private static async Task<IResult> Delete(Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var hunt = await LoadHunt(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        db.Hunts.Remove(hunt); // its sessions and their phones go with it
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Brings the cards up to date after the Blueprint changed: new Scenes get a card, deleted Scenes lose theirs,
    /// and the tokens of cards that already exist never change.
    /// </summary>
    private static async Task<IResult> SyncEntryPoints(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var hunt = await LoadHunt(db, id, user, ct);
        if (hunt is null) return Results.NotFound();

        hunt.SyncEntryPoints(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(HuntDto.From(hunt));
    }

    /// <summary>Starts a play-through. The Blueprint is frozen into it: later edits do not affect this game.</summary>
    private static async Task<IResult> StartSession(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var hunt = await db.Hunts.AsNoTracking()
            .Include(h => h.Scenes).Include(h => h.Connections)
            .FirstOrDefaultAsync(h => h.Id == id && h.OwnerId == owner, ct);
        if (hunt is null) return Results.NotFound();

        for (var attempt = 0; attempt < JoinCodeAttempts; attempt++)
        {
            var session = Session.Start(hunt, JoinCodes.Generate(), clock.GetUtcNow());
            db.Sessions.Add(session);
            try
            {
                await db.SaveChangesAsync(ct);
                return Results.Created($"/api/sessions/{session.Id}", SessionDto.From(session));
            }
            catch (DbUpdateException)
            {
                // Almost certainly the join code collided with an existing one: try another.
                db.Entry(session).State = EntityState.Detached;
            }
        }

        throw new InvalidOperationException("Could not find a free join code.");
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

    // ---- Loading (always scoped to the signed-in author, so someone else's data looks like it does not exist) ----

    private static Task<Hunt?> LoadHunt(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        return db.Hunts.Include(h => h.EntryPoints).Include(h => h.Scenes).Include(h => h.Connections)
            .FirstOrDefaultAsync(h => h.Id == id && h.OwnerId == owner, ct);
    }
}

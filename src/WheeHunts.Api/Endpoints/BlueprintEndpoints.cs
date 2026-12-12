using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api.Auth;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

/// <summary>
/// Blueprints: reusable fragments that an author lifts out of a hunt, or builds on their own, and copies into hunts. The
/// content is edited through the endpoints shared with hunts (<see cref="PlanEndpoints"/>); this adds the list, creating one
/// and marking the entry and exit scene.
/// </summary>
public static class BlueprintEndpoints
{
    public const string Path = "/api/blueprints";

    public static IEndpointRouteBuilder MapBlueprintEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Path).RequireAuthorization();

        group.MapGet("/", List);
        group.MapPost("/", Create);
        group.MapPut("/{id:guid}/entry-exit", SetEntryAndExit);
        group.MapContent<Blueprint>(Path);

        return app;
    }

    private static async Task<IResult> List(ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        // The author's own, and the public ones (the built-in recipes), which they may add but never change.
        var rows = await db.Blueprints
            .AsNoTracking()
            .Where(b => b.OwnerId == owner || b.IsPublic)
            .OrderByDescending(b => b.UpdatedAt)
            .Select(b => new { b.Id, b.Title, b.Description, b.Language, Scenes = b.Scenes.Count, b.UpdatedAt, b.IsPublic, b.OwnerId, b.RecipeJson })
            .ToListAsync(ct);
        var items = rows.Select(b => new BlueprintSummaryDto(
            b.Id, b.Title, b.Description, b.Language, b.Scenes, b.UpdatedAt,
            b.IsPublic, b.OwnerId == owner, RecipeInfo.FromJson(b.RecipeJson))).ToList();
        return Results.Ok(items);
    }

    /// <summary>
    /// A blueprint the author may read: their own, or a public one. Changing anything still goes through
    /// <see cref="PlanEndpoints.Load{TPlan}"/>, which is the owner's alone. Someone else's private blueprint is not found.
    /// </summary>
    internal static async Task<Blueprint?> LoadReadable(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        return await db.Blueprints.Include(b => b.Scenes).Include(b => b.Connections)
            .FirstOrDefaultAsync(b => b.Id == id && (b.OwnerId == owner || b.IsPublic), ct);
    }

    private static async Task<IResult> Create(
        BlueprintRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = Blueprint.Create(
            user.GetAuthorId(), request.Title, request.Description, request.Language, clock.GetUtcNow());
        db.Blueprints.Add(blueprint);
        await db.SaveChangesAsync(ct);
        return Results.Created($"{Path}/{blueprint.Id}", PlanDto.From(blueprint));
    }

    /// <summary>Marks the scene that leads into a blueprint and the scene that leads out of it (either may be null).</summary>
    private static async Task<IResult> SetEntryAndExit(
        Guid id, EntryAndExitRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await PlanEndpoints.Load<Blueprint>(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetEntryAndExit(request.EntrySceneId, request.ExitSceneId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(blueprint));
    }
}

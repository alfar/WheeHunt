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
        var items = await db.Blueprints
            .AsNoTracking()
            .Where(b => b.OwnerId == owner)
            .OrderByDescending(b => b.UpdatedAt)
            .Select(b => new BlueprintSummaryDto(
                b.Id, b.Title, b.Description, b.Language, b.Scenes.Count, b.UpdatedAt))
            .ToListAsync(ct);
        return Results.Ok(items);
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

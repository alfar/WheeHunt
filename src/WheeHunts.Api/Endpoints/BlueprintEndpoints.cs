using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api.Auth;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;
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
        group.MapPut("/{id:guid}/visibility", SetVisibility);
        group.MapPut("/{id:guid}/details", SetDetails);
        group.MapContent<Blueprint>(Path);

        return app;
    }

    /// <summary>
    /// The author's own blueprints and the public ones (which they may read, add and merge but never change). <c>scope</c> is
    /// <c>mine</c>, <c>public</c> (every public one, the author's too) or omitted for both. <c>language</c>, when given, keeps
    /// only blueprints in that language (a blueprint with no language is then left out).
    /// </summary>
    private static async Task<IResult> List(
        string? scope, string? language, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        var query = db.Blueprints.AsNoTracking();
        query = scope?.ToLowerInvariant() switch
        {
            "mine" => query.Where(b => b.OwnerId == owner),
            "public" => query.Where(b => b.IsPublic),
            _ => query.Where(b => b.OwnerId == owner || b.IsPublic),
        };

        if (!string.IsNullOrWhiteSpace(language))
        {
            var wanted = language.Trim().ToLowerInvariant();
            query = query.Where(b => b.Language != null && b.Language.ToLower() == wanted);
        }

        var rows = await query
            .OrderByDescending(b => b.UpdatedAt)
            .Select(b => new
            {
                b.Id, b.Title, b.Description, b.Language, Scenes = b.Scenes.Count, b.UpdatedAt, b.IsPublic, b.OwnerId,
                b.AgeMin, b.AgeMax, b.PrepMinutes, b.Reusable, b.Yields,
                Materials = b.Materials.Select(m => new { m.MaterialId, m.Kind, m.Quantity, m.Optional }).ToList(),
            })
            .ToListAsync(ct);
        var items = rows.Select(b => new BlueprintSummaryDto(
            b.Id, b.Title, b.Description, b.Language, b.Scenes, b.UpdatedAt,
            b.IsPublic, b.OwnerId == owner,
            BlueprintDetailsDto.From(DetailsOf(b.AgeMin, b.AgeMax, b.PrepMinutes, b.Reusable, b.Yields,
                b.Materials.Select(m => new MaterialRequirement(m.MaterialId, m.Kind, m.Quantity, m.Optional)).ToList())))).ToList();
        return Results.Ok(items);
    }

    private static BlueprintDetails? DetailsOf(
        int? ageMin, int? ageMax, int? prepMinutes, bool reusable, string? yields, IReadOnlyList<MaterialRequirement> materials)
    {
        var details = new BlueprintDetails(ageMin, ageMax, prepMinutes, reusable, yields, materials);
        return details.IsEmpty ? null : details;
    }

    /// <summary>
    /// Publishes a blueprint (every author can then list, read, add and merge it) or makes it private again. Only the owner
    /// can. Copies that were already made are not affected, and a public blueprint never holds a private photo.
    /// </summary>
    private static async Task<IResult> SetVisibility(
        Guid id, VisibilityRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await PlanEndpoints.Load<Blueprint>(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetPublic(request.IsPublic, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(blueprint));
    }

    /// <summary>
    /// Replaces what a blueprint says about itself (age, preparation, materials). Each material has to be in the catalogue;
    /// whether it is a material or a tool comes from there.
    /// </summary>
    private static async Task<IResult> SetDetails(
        Guid id, BlueprintDetailsRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, MaterialCatalogue catalogue,
        TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await PlanEndpoints.Load<Blueprint>(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        var materials = new List<MaterialRequirement>();
        foreach (var m in request.Materials ?? [])
        {
            var material = catalogue.FindMaterial(m.Id)
                ?? throw new DomainException(
                    "blueprint.details.material.unknown", $"There is no material '{m.Id}'.",
                    new Dictionary<string, object?> { ["id"] = m.Id });
            materials.Add(new MaterialRequirement(material.Id, material.Kind, m.Quantity, m.Optional));
        }

        blueprint.SetDetails(
            new BlueprintDetails(request.AgeMin, request.AgeMax, request.PrepMinutes, request.Reusable, request.Yields, materials),
            clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(blueprint));
    }

    /// <summary>
    /// A blueprint the author may read: their own, or a public one. Changing anything still goes through
    /// <see cref="PlanEndpoints.Load{TPlan}"/>, which is the owner's alone. Someone else's private blueprint is not found.
    /// </summary>
    internal static async Task<Blueprint?> LoadReadable(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        return await db.Blueprints.Include(b => b.Scenes).Include(b => b.Connections).AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == id && (b.OwnerId == owner || b.IsPublic), ct);
    }

    private static async Task<IResult> Create(
        NewBlueprintRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var blueprint = Blueprint.Create(user.GetAuthorId(), request.Title, request.Description, request.Language, now);
        if (request.BlueprintId is { } sourceId)
        {
            // Someone else's private blueprint and a missing one are the same "not found". The copy is always private.
            var source = await LoadReadable(db, sourceId, user, ct)
                ?? throw new DomainException("blueprint.not-found", "There is no such blueprint.", kind: DomainErrorKind.NotFound);
            var added = blueprint.AddFragment(source, now);
            blueprint.SetEntryAndExit(
                source.EntrySceneId is { } entry ? added.Scenes.GetValueOrDefault(entry) : null,
                source.ExitSceneId is { } exit ? added.Scenes.GetValueOrDefault(exit) : null,
                now);
            blueprint.SetDetails(source.Details, now);
        }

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

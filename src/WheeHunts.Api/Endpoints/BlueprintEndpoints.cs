using System.Security.Claims;
using System.Text.Json;
using Media.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WheeHunts.Api.Attachments;
using WheeHunts.Api.Auth;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

public static class BlueprintEndpoints
{
    public static IEndpointRouteBuilder MapBlueprintEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/blueprints").RequireAuthorization();

        group.MapGet("/", List);
        group.MapPost("/", Create);
        group.MapGet("/{id:guid}", Get);
        group.MapPut("/{id:guid}", Update);
        group.MapDelete("/{id:guid}", Delete);
        group.MapPut("/{id:guid}/start-scene", SetStartScene);

        group.MapPost("/{id:guid}/scenes", AddScene);
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}", UpdateScene);
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}/blocks", SetBlocks);
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}/setup-blocks", SetSetupBlocks);
        group.MapPost("/{id:guid}/scenes/{sceneId:guid}/recipes", AddRecipe);
        group.MapPut("/{id:guid}/characters", SetCharacters);
        group.MapPut("/{id:guid}/items", SetItems);
        group.MapPut("/{id:guid}/rules", SetRules);
        group.MapDelete("/{id:guid}/scenes/{sceneId:guid}", RemoveScene);

        group.MapPost("/{id:guid}/connections", Connect);
        group.MapPut("/{id:guid}/connections/{connectionId:guid}", SetConnectionEnforced);
        group.MapGet("/{id:guid}/validation", Validate);
        group.MapDelete("/{id:guid}/connections/{connectionId:guid}", Disconnect);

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
        return Results.Created($"/api/blueprints/{blueprint.Id}", BlueprintDto.From(blueprint));
    }

    private static async Task<IResult> Get(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        return blueprint is null ? Results.NotFound() : Results.Ok(BlueprintDto.From(blueprint));
    }

    private static async Task<IResult> Update(
        Guid id, BlueprintRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.UpdateDetails(request.Title, request.Description, request.Language, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(BlueprintDto.From(blueprint));
    }

    private static async Task<IResult> Delete(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        // Hunts (and the games played on them) depend on the blueprint; deleting it would orphan them.
        if (await db.Hunts.AnyAsync(h => h.BlueprintId == id, ct))
        {
            throw new DomainException(
                "blueprint.in-use", "This blueprint has hunts. Delete the hunts first.", kind: DomainErrorKind.Conflict);
        }

        db.Blueprints.Remove(blueprint);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> SetStartScene(
        Guid id, StartSceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetStartScene(request.SceneId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(BlueprintDto.From(blueprint));
    }

    private static async Task<IResult> AddScene(
        Guid id, SceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        var scene = blueprint.AddScene(
            request.Title, request.Description, request.Medium, request.Place, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/blueprints/{id}/scenes/{scene.Id}", SceneDto.From(scene));
    }

    private static async Task<IResult> UpdateScene(
        Guid id, Guid sceneId, SceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.UpdateScene(
            sceneId, request.Title, request.Description, request.Medium, request.Place, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(blueprint.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>Replaces a Scene's whole layout (an array of content blocks).</summary>
    private static async Task<IResult> SetBlocks(
        Guid id, Guid sceneId, [FromBody] JsonElement blocks, ClaimsPrincipal user, WheeHuntsDbContext db,
        IMediaService media, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        await BlueprintMedia.EnsurePublicAsync(blocks, media, ct);
        blueprint.SetSceneBlocks(sceneId, blocks, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(blueprint.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>Replaces a Scene's content for the parent: an array of setup blocks, each tagged with its section.</summary>
    private static async Task<IResult> SetSetupBlocks(
        Guid id, Guid sceneId, [FromBody] JsonElement blocks, ClaimsPrincipal user, WheeHuntsDbContext db,
        IMediaService media, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        await BlueprintMedia.EnsurePublicAsync(blocks, media, ct);
        blueprint.SetSceneSetupBlocks(sceneId, blocks, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(blueprint.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>Copies a catalogue recipe's content into a Scene's setup blocks.</summary>
    private static async Task<IResult> AddRecipe(
        Guid id, Guid sceneId, AddRecipeRequest request, ClaimsPrincipal user, WheeHuntsDbContext db,
        MaterialCatalogue catalogue, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        var recipe = catalogue.FindRecipe(request.RecipeId ?? "") ?? throw CatalogueEndpoints.RecipeNotFound(request.RecipeId ?? "");
        blueprint.AddRecipeToScene(sceneId, recipe, request.Language ?? CatalogueEndpoints.RequestLanguage(), clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(blueprint.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>Replaces the Characters players can take.</summary>
    private static async Task<IResult> SetCharacters(
        Guid id, [FromBody] JsonElement characters, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetCharacters(characters, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(BlueprintDto.From(blueprint));
    }

    /// <summary>Replaces the item definitions (name, description and icon of each item). Icons must be public images.</summary>
    private static async Task<IResult> SetItems(
        Guid id, [FromBody] JsonElement items, ClaimsPrincipal user, WheeHuntsDbContext db, IMediaService media,
        TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        await BlueprintMedia.EnsurePublicAsync(items, media, ct);
        blueprint.SetItems(items, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(BlueprintDto.From(blueprint));
    }

    /// <summary>Replaces the rules (Interactions and State defaults).</summary>
    private static async Task<IResult> SetRules(
        Guid id, [FromBody] JsonElement rules, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetRules(rules, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(BlueprintDto.From(blueprint));
    }

    private static async Task<IResult> RemoveScene(
        Guid id, Guid sceneId, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.RemoveScene(sceneId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Connect(
        Guid id, ConnectionRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        var connection = blueprint.Connect(request.FromSceneId, request.ToSceneId, request.Enforced, clock.GetUtcNow(), request.UnlockWhen);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/blueprints/{id}/connections/{connection.Id}", ConnectionDto.From(connection));
    }

    private static async Task<IResult> SetConnectionEnforced(
        Guid id, Guid connectionId, ConnectionEnforcedRequest request, ClaimsPrincipal user, WheeHuntsDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.SetConnection(connectionId, request.Enforced, request.UnlockWhen, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(ConnectionDto.From(blueprint.Connections.Single(c => c.Id == connectionId)));
    }

    /// <summary>What the validator finds in the Blueprint: scenes nobody can reach, locks that cannot open, unknown items.</summary>
    private static async Task<IResult> Validate(Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        return blueprint is null ? Results.NotFound() : Results.Ok(new ValidationDto(BlueprintValidator.Validate(blueprint)));
    }

    private static async Task<IResult> Disconnect(
        Guid id, Guid connectionId, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct)
    {
        var blueprint = await Load(db, id, user, ct);
        if (blueprint is null) return Results.NotFound();

        blueprint.Disconnect(connectionId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// Loads a blueprint only if it belongs to the signed-in author. Someone else's blueprint looks exactly
    /// like a missing one (404), so ids do not reveal what exists.
    /// </summary>
    private static Task<Blueprint?> Load(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        var owner = user.GetAuthorId();
        return db.Blueprints
            .Include(b => b.Scenes)
            .Include(b => b.Connections)
            .FirstOrDefaultAsync(b => b.Id == id && b.OwnerId == owner, ct);
    }
}

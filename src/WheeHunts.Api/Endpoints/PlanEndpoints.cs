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
using WheeHunts.Domain.Hunts;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Endpoints;

/// <summary>
/// The content endpoints that a hunt and a blueprint share: the scenes, blocks, connections, roles, items and rules are
/// edited the same way whichever of the two it is, so both route groups (<c>/api/hunts/{id}/...</c> and
/// <c>/api/blueprints/{id}/...</c>) are mapped from here. What differs is only checked where it must be: an image in a
/// blueprint has to be public, one in a hunt may also be the author's own private photo (<see cref="BlueprintMedia"/>).
/// </summary>
internal static class PlanEndpoints
{
    /// <summary>Maps the shared endpoints onto <paramref name="group"/>, whose address is <paramref name="basePath"/>.</summary>
    public static void MapContent<TPlan>(this RouteGroupBuilder group, string basePath) where TPlan : Plan
    {
        group.MapGet("/{id:guid}", Get<TPlan>);
        group.MapPut("/{id:guid}", UpdateDetails<TPlan>);
        group.MapDelete("/{id:guid}", Delete<TPlan>);
        group.MapPut("/{id:guid}/start-scene", SetStartScene<TPlan>);
        group.MapGet("/{id:guid}/validation", Validate<TPlan>);

        group.MapPost("/{id:guid}/scenes", (Guid id, SceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
            AddScene<TPlan>(basePath, id, request, user, db, clock, ct));
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}", UpdateScene<TPlan>);
        group.MapDelete("/{id:guid}/scenes/{sceneId:guid}", RemoveScene<TPlan>);
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}/blocks", SetBlocks<TPlan>);
        group.MapPut("/{id:guid}/scenes/{sceneId:guid}/setup-blocks", SetSetupBlocks<TPlan>);
        group.MapPost("/{id:guid}/scenes/{sceneId:guid}/merge", MergeScene<TPlan>);

        group.MapPut("/{id:guid}/characters", SetCharacters<TPlan>);
        group.MapPut("/{id:guid}/items", SetItems<TPlan>);
        group.MapPut("/{id:guid}/rules", SetRules<TPlan>);

        group.MapPost("/{id:guid}/connections", (Guid id, ConnectionRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct) =>
            Connect<TPlan>(basePath, id, request, user, db, clock, ct));
        group.MapPut("/{id:guid}/connections/{connectionId:guid}", SetConnection<TPlan>);
        group.MapDelete("/{id:guid}/connections/{connectionId:guid}", Disconnect<TPlan>);
    }

    // ---- The plan itself ----

    private static async Task<IResult> Get<TPlan>(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct) where TPlan : Plan
    {
        var plan = await LoadReadable<TPlan>(db, id, user, ct);
        return plan is null ? Results.NotFound() : Results.Ok(PlanDto.From(plan, user.GetAuthorId()));
    }

    private static async Task<IResult> UpdateDetails<TPlan>(
        Guid id, BlueprintRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.UpdateDetails(request.Title, request.Description, request.Language, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(plan));
    }

    private static async Task<IResult> Delete<TPlan>(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        // A hunt holds its own copy of whatever it took from a blueprint, so deleting a blueprint never affects a hunt.
        // Deleting a hunt takes its sessions and their phones with it.
        db.Remove(plan);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> SetStartScene<TPlan>(
        Guid id, StartSceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.SetStartScene(request.SceneId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(plan));
    }

    /// <summary>
    /// What the validator finds: scenes nobody can reach, locks that cannot open, unknown items, and (for a hunt only) every
    /// field still to fill in. A blueprint is never checked for completeness.
    /// </summary>
    private static async Task<IResult> Validate<TPlan>(
        Guid id, ClaimsPrincipal user, WheeHuntsDbContext db, CancellationToken ct) where TPlan : Plan
    {
        var plan = await LoadReadable<TPlan>(db, id, user, ct);
        return plan is null ? Results.NotFound() : Results.Ok(new ValidationDto(PlanValidator.Validate(plan)));
    }

    // ---- Scenes ----

    private static async Task<IResult> AddScene<TPlan>(
        string basePath, Guid id, SceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        var now = clock.GetUtcNow();
        var scene = plan.AddScene(request.Title, request.Description, request.Medium, request.Place, now);
        SyncCards(plan, now);
        await db.SaveChangesAsync(ct);
        return Results.Created($"{basePath}/{id}/scenes/{scene.Id}", SceneDto.From(scene));
    }

    private static async Task<IResult> UpdateScene<TPlan>(
        Guid id, Guid sceneId, SceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.UpdateScene(sceneId, request.Title, request.Description, request.Medium, request.Place, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(plan.Scenes.Single(s => s.Id == sceneId)));
    }

    private static async Task<IResult> RemoveScene<TPlan>(
        Guid id, Guid sceneId, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
        where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        var now = clock.GetUtcNow();
        plan.RemoveScene(sceneId, now);
        SyncCards(plan, now);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>Replaces a Scene's whole layout (an array of content blocks).</summary>
    private static async Task<IResult> SetBlocks<TPlan>(
        Guid id, Guid sceneId, [FromBody] JsonElement blocks, ClaimsPrincipal user, WheeHuntsDbContext db,
        IMediaService media, TimeProvider clock, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        await BlueprintMedia.EnsureAsync(plan, blocks, media, ct);
        plan.SetSceneBlocks(sceneId, blocks, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(plan.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>Replaces a Scene's content for the parent: an array of setup blocks, each tagged with its section.</summary>
    private static async Task<IResult> SetSetupBlocks<TPlan>(
        Guid id, Guid sceneId, [FromBody] JsonElement blocks, ClaimsPrincipal user, WheeHuntsDbContext db,
        IMediaService media, TimeProvider clock, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        await BlueprintMedia.EnsureAsync(plan, blocks, media, ct);
        plan.SetSceneSetupBlocks(sceneId, blocks, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(SceneDto.From(plan.Scenes.Single(s => s.Id == sceneId)));
    }

    /// <summary>
    /// Merges one scene of a blueprint the author may read (their own, or a public one) into a scene of this plan: its blocks
    /// and setup blocks go at the end, and the items, roles, state and rules it needs are added. Whatever points outside
    /// that one scene is left out and listed in the response. Nothing but this scene's content changes.
    /// </summary>
    private static async Task<IResult> MergeScene<TPlan>(
        Guid id, Guid sceneId, MergeSceneRequest request, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        // Someone else's private blueprint looks exactly like a missing one.
        var source = await BlueprintEndpoints.LoadReadable(db, request.BlueprintId, user, ct)
            ?? throw new DomainException("blueprint.not-found", "There is no such blueprint.", kind: DomainErrorKind.NotFound);
        var merged = plan.MergeIntoScene(sceneId, source, request.SceneId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(new MergeSceneResponse(
            PlanDto.From(plan), merged.LeftOut.Select(l => new LeftOutDto(l.Kind, l.Id, l.Reason)).ToList()));
    }

    // ---- Roles, items, rules ----

    /// <summary>Replaces the Characters players can take.</summary>
    private static async Task<IResult> SetCharacters<TPlan>(
        Guid id, [FromBody] JsonElement characters, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.SetCharacters(characters, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(plan));
    }

    /// <summary>Replaces the item definitions (name, description and icon of each item).</summary>
    private static async Task<IResult> SetItems<TPlan>(
        Guid id, [FromBody] JsonElement items, ClaimsPrincipal user, WheeHuntsDbContext db, IMediaService media,
        TimeProvider clock, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        await BlueprintMedia.EnsureAsync(plan, items, media, ct);
        plan.SetItems(items, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(plan));
    }

    /// <summary>Replaces the rules (Interactions and State defaults).</summary>
    private static async Task<IResult> SetRules<TPlan>(
        Guid id, [FromBody] JsonElement rules, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock,
        CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.SetRules(rules, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(PlanDto.From(plan));
    }

    // ---- Connections ----

    private static async Task<IResult> Connect<TPlan>(
        string basePath, Guid id, ConnectionRequest request, ClaimsPrincipal user, WheeHuntsDbContext db,
        TimeProvider clock, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        var connection = plan.Connect(request.FromSceneId, request.ToSceneId, request.Enforced, clock.GetUtcNow(), request.UnlockWhen);
        await db.SaveChangesAsync(ct);
        return Results.Created($"{basePath}/{id}/connections/{connection.Id}", ConnectionDto.From(connection));
    }

    private static async Task<IResult> SetConnection<TPlan>(
        Guid id, Guid connectionId, ConnectionEnforcedRequest request, ClaimsPrincipal user, WheeHuntsDbContext db,
        TimeProvider clock, CancellationToken ct) where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.SetConnection(connectionId, request.Enforced, request.UnlockWhen, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.Ok(ConnectionDto.From(plan.Connections.Single(c => c.Id == connectionId)));
    }

    private static async Task<IResult> Disconnect<TPlan>(
        Guid id, Guid connectionId, ClaimsPrincipal user, WheeHuntsDbContext db, TimeProvider clock, CancellationToken ct)
        where TPlan : Plan
    {
        var plan = await Load<TPlan>(db, id, user, ct);
        if (plan is null) return Results.NotFound();

        plan.Disconnect(connectionId, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    // ---- Shared helpers ----

    /// <summary>
    /// Like <see cref="Load{TPlan}"/>, for reading only: a blueprint may also be a public one (a built-in recipe), a hunt
    /// still only its owner's.
    /// </summary>
    internal static async Task<TPlan?> LoadReadable<TPlan>(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
        where TPlan : Plan =>
        typeof(TPlan) == typeof(Blueprint)
            ? (TPlan?)(Plan?)await BlueprintEndpoints.LoadReadable(db, id, user, ct)
            : await Load<TPlan>(db, id, user, ct);

    /// <summary>
    /// Loads a plan of this kind only if it belongs to the signed-in author. Someone else's hunt or blueprint looks exactly
    /// like a missing one (404), so ids do not reveal what exists, and a hunt id is not found under /api/blueprints (or the
    /// other way round). Everything that changes a plan loads it this way, so a public blueprint is read-only for others.
    /// </summary>
    internal static Task<TPlan?> Load<TPlan>(WheeHuntsDbContext db, Guid id, ClaimsPrincipal user, CancellationToken ct)
        where TPlan : Plan
    {
        var owner = user.GetAuthorId();
        // Split, because scenes, connections and (for a blueprint) materials are three collections: one query would multiply them.
        var plans = db.Set<TPlan>().Include(p => p.Scenes).Include(p => p.Connections).AsSplitQuery();
        var withCards = typeof(TPlan) == typeof(Hunt) ? plans.Include(nameof(Hunt.EntryPoints)) : plans;
        return withCards.FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == owner, ct);
    }

    /// <summary>
    /// A hunt has a card for every scene. Cards are made here, as scenes come and go, so there is never a scene a phone cannot
    /// be sent to; tokens that exist never change (see <see cref="Hunt.SyncEntryPoints"/>).
    /// </summary>
    internal static void SyncCards(Plan plan, DateTimeOffset now)
    {
        if (plan is Hunt hunt)
        {
            hunt.SyncEntryPoints(now);
        }
    }
}

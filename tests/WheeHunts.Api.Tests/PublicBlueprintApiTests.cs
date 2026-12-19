using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Publishing a blueprint, what it says about itself (age, preparation, materials), the language filter, and merging one scene
/// of a blueprint into a scene. The security boundaries are the point: who may publish, change, read and merge what.
/// </summary>
public class PublicBlueprintApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<Guid> CreateBlueprint(HttpClient client, string title, string? language = "da")
    {
        var response = await client.PostAsJsonAsync("/api/blueprints", new { title, language }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateHunt(HttpClient client, string title = "Min jagt") =>
        (await Json(await client.PostAsJsonAsync("/api/hunts", new { title, language = "da" }, Ct))).GetProperty("id").GetGuid();

    private static async Task<Guid> AddScene(HttpClient client, string basePath, Guid plan, string title)
    {
        var response = await client.PostAsJsonAsync($"{basePath}/{plan}/scenes", new { title, medium = "Virtual" }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private static async Task Put(HttpClient client, string url, string json) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsync(url, Body(json), Ct)).StatusCode);

    /// <summary>A blueprint with one scene "Chart": a code word <c>gate</c>, a handout, an item and a rule about another block.</summary>
    private static async Task<(Guid Id, Guid Scene)> ChartBlueprint(HttpClient client, string title = "Kodeark", string? language = "da")
    {
        var id = await CreateBlueprint(client, title, language);
        var scene = await AddScene(client, "/api/blueprints", id, "Chart");
        await Put(client, $"/api/blueprints/{id}/scenes/{scene}/blocks",
            """[ { "id": "gate", "type": "code-word", "config": { "answer": "MORSE" } } ]""");
        await Put(client, $"/api/blueprints/{id}/scenes/{scene}/setup-blocks",
            """[ { "id": "sheet", "section": "handout", "type": "text", "config": { "text": "A = .-" } } ]""");
        await Put(client, $"/api/blueprints/{id}/items", """[ { "id": "key", "name": "Key" } ]""");
        await Put(client, $"/api/blueprints/{id}/rules", """
            { "interactions": [
                { "id": "give-key", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                  "effects": [ { "type": "grantItem", "item": "key" } ] },
                { "id": "elsewhere", "on": { "type": "puzzleSolved", "puzzle": "not-here" },
                  "effects": [ { "type": "grantItem", "item": "key" } ] } ] }
            """);
        return (id, scene);
    }

    private static async Task Publish(HttpClient client, Guid id, bool isPublic = true) =>
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/blueprints/{id}/visibility", new { isPublic }, Ct)).StatusCode);

    private static async Task<List<JsonElement>> List(HttpClient client, string query = "") =>
        (await Json(await client.GetAsync($"/api/blueprints{query}", Ct))).EnumerateArray().ToList();

    // ---- The seed script ----

    private static string ScriptPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "db", "recipe-blueprints.sql");
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException("db/recipe-blueprints.sql was not found above the test folder.");
    }

    /// <summary>Runs the script as psql would, with the owner variable replaced by the author's id. The public blueprints of earlier tests go first.</summary>
    private async Task LoadScriptAsync(Guid owner, bool reset)
    {
        var sql = (await File.ReadAllTextAsync(ScriptPath(), Ct)).Replace(":'owner'::uuid", $"'{owner}'::uuid");
        Assert.DoesNotContain(":'owner'", sql);
        if (reset) sql = "DELETE FROM plans WHERE \"IsPublic\" = TRUE;\n" + sql;

        using var scope = factory.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<WheeHunts.Infrastructure.WheeHuntsDbContext>().Database.GetDbConnection();
        await connection.OpenAsync(Ct);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(Ct);
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    [Fact]
    public async Task The_seed_script_loads_the_recipes_as_ordinary_public_blueprints_and_can_run_again()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var ownerId = (await Json(await owner.GetAsync("/api/auth/me", Ct))).GetProperty("userId").GetGuid();

        await LoadScriptAsync(ownerId, reset: true);
        var recipes = (await List(stranger, "?scope=public")).ToList();

        Assert.True(recipes.Count >= 20, $"expected at least 20 public blueprints, found {recipes.Count}");
        Assert.Equal(recipes.Count / 2, recipes.Count(r => r.GetProperty("language").GetString() == "da"));
        Assert.All(recipes, r =>
        {
            Assert.False(r.GetProperty("mine").GetBoolean());
            Assert.Equal(1, r.GetProperty("sceneCount").GetInt32());
            Assert.True(r.GetProperty("details").GetProperty("prepMinutes").GetInt32() > 0);
            Assert.NotEmpty(r.GetProperty("details").GetProperty("materials").EnumerateArray());
        });
        var box = recipes.Single(r => r.GetProperty("title").GetString() == "Braille message");
        var materials = box.GetProperty("details").GetProperty("materials").EnumerateArray().ToList();
        Assert.Contains(materials, m => m.GetProperty("kind").GetString() == "tool");
        Assert.Contains(materials, m => m.GetProperty("kind").GetString() == "material");
        Assert.Equal(1, (await List(stranger, "?scope=public&language=en")).Count(r => r.GetProperty("title").GetString() == "Braille message"));

        // Running it again leaves what is there alone (no second set of materials either).
        await LoadScriptAsync(ownerId, reset: false);
        var again = (await List(stranger, "?scope=public")).Single(r => r.GetProperty("id").GetGuid() == box.GetProperty("id").GetGuid());
        Assert.Equal(materials.Count, again.GetProperty("details").GetProperty("materials").GetArrayLength());
        Assert.Equal(recipes.Count, (await List(stranger, "?scope=public")).Count);
    }

    // ---- Publishing ----

    [Fact]
    public async Task A_new_blueprint_is_private()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var id = await CreateBlueprint(owner, "Privat");

        Assert.DoesNotContain(await List(stranger), b => b.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/blueprints/{id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_published_blueprint_can_be_listed_read_and_added_by_others_but_not_changed()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (id, scene) = await ChartBlueprint(owner);
        await Publish(owner, id);

        var listed = (await List(stranger)).Single(b => b.GetProperty("id").GetGuid() == id);
        Assert.True(listed.GetProperty("isPublic").GetBoolean());
        Assert.False(listed.GetProperty("mine").GetBoolean());
        var read = await Json(await stranger.GetAsync($"/api/blueprints/{id}", Ct));
        Assert.False(read.GetProperty("mine").GetBoolean());

        // Everything that changes it is the owner's alone, and says "not found" like any plan that is not yours.
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/blueprints/{id}", new { title = "Mine now" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/blueprints/{id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync($"/api/blueprints/{id}/scenes/{scene}/setup-blocks", Body("[]"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/blueprints/{id}/visibility", new { isPublic = false }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/blueprints/{id}/details", new { prepMinutes = 5 }, Ct)).StatusCode);
        Assert.Equal("Kodeark", (await Json(await owner.GetAsync($"/api/blueprints/{id}", Ct))).GetProperty("title").GetString());

        // Added to a hunt, it is a copy.
        var hunt = await CreateHunt(stranger);
        var added = await Json(await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = id }, Ct));
        Assert.Equal(1, added.GetProperty("hunt").GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task Unpublishing_hides_it_again_but_copies_already_made_stay()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (id, _) = await ChartBlueprint(owner);
        await Publish(owner, id);
        var hunt = await CreateHunt(stranger);
        Assert.Equal(HttpStatusCode.OK, (await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = id }, Ct)).StatusCode);

        await Publish(owner, id, isPublic: false);

        Assert.DoesNotContain(await List(stranger), b => b.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/blueprints/{id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = id }, Ct)).StatusCode);
        Assert.Equal(1, (await Json(await stranger.GetAsync($"/api/hunts/{hunt}", Ct))).GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task Only_a_signed_in_author_can_list_or_publish()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var id = await CreateBlueprint(owner, "Offentlig");
        await Publish(owner, id);
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/blueprints", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/blueprints/{id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"/api/blueprints/{id}/visibility", new { isPublic = false }, Ct)).StatusCode);
    }

    [Fact]
    public async Task A_hunt_cannot_be_published_or_given_details_through_the_blueprint_endpoints()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var hunt = await CreateHunt(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/blueprints/{hunt}/visibility", new { isPublic = true }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/blueprints/{hunt}/details", new { prepMinutes = 5 }, Ct)).StatusCode);
    }

    // ---- Language ----

    [Fact]
    public async Task The_list_can_be_filtered_by_language_and_by_scope()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var viewer = await factory.CreateAuthorClientAsync("Viewer");
        var da = await CreateBlueprint(owner, "Dansk", "da");
        var en = await CreateBlueprint(owner, "English", "en");
        var none = await CreateBlueprint(owner, "Ingen", null);
        var mineEn = await CreateBlueprint(viewer, "My own", "en");
        foreach (var id in new[] { da, en, none }) await Publish(owner, id);

        // Other tests in this class publish blueprints too, so only the four made here are looked at.
        Guid[] mine = [da, en, none, mineEn];
        Guid[] Ids(IEnumerable<JsonElement> items) => items.Select(b => b.GetProperty("id").GetGuid()).Where(mine.Contains).ToArray();

        var english = Ids(await List(viewer, "?language=en"));
        Assert.Contains(en, english);
        Assert.Contains(mineEn, english); // the filter applies to the viewer's own too
        Assert.DoesNotContain(da, english);
        Assert.DoesNotContain(none, english); // no language: not a match

        Assert.Contains(da, Ids(await List(viewer, "?language=DA"))); // not case sensitive
        Assert.Equal([en], Ids(await List(viewer, "?scope=public&language=en")));

        var everything = Ids(await List(viewer));
        Assert.Contains(none, everything);
        Assert.Contains(mineEn, everything);
        Assert.Equal([mineEn], Ids(await List(viewer, "?scope=mine")));
    }

    // ---- Details ----

    [Fact]
    public async Task Details_are_saved_replaced_and_cleared_and_the_kind_comes_from_the_catalogue()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var id = await CreateBlueprint(owner, "Med detaljer");

        var saved = await Json(await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", new
        {
            ageMin = 8, ageMax = 14, prepMinutes = 25, reusable = true, yields = "a code word",
            materials = new object[] { new { id = "paper", quantity = 2 }, new { id = "printer" }, new { id = "card-stock", optional = true } },
        }, Ct));

        var details = saved.GetProperty("details");
        Assert.Equal((8, 14, 25, true, "a code word"),
            (details.GetProperty("ageMin").GetInt32(), details.GetProperty("ageMax").GetInt32(), details.GetProperty("prepMinutes").GetInt32(),
             details.GetProperty("reusable").GetBoolean(), details.GetProperty("yields").GetString()));
        var materials = details.GetProperty("materials").EnumerateArray().ToDictionary(m => m.GetProperty("id").GetString()!);
        Assert.Equal("material", materials["paper"].GetProperty("kind").GetString());
        Assert.Equal(2, materials["paper"].GetProperty("quantity").GetInt32());
        Assert.Equal("tool", materials["printer"].GetProperty("kind").GetString()); // the author did not say; the catalogue does
        Assert.True(materials["card-stock"].GetProperty("optional").GetBoolean());

        // The list shows it too.
        var listed = (await List(owner)).Single(b => b.GetProperty("id").GetGuid() == id);
        Assert.Equal(3, listed.GetProperty("details").GetProperty("materials").GetArrayLength());

        // A new request replaces the whole thing.
        var replaced = await Json(await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", new { prepMinutes = 5, materials = new object[] { new { id = "drill" } } }, Ct));
        Assert.Equal(["drill"], replaced.GetProperty("details").GetProperty("materials").EnumerateArray().Select(m => m.GetProperty("id").GetString()).ToArray());
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("details").GetProperty("ageMin").ValueKind);

        // An empty request clears it.
        var cleared = await Json(await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", new { }, Ct));
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("details").ValueKind);
        Assert.Equal(JsonValueKind.Null, (await List(owner)).Single(b => b.GetProperty("id").GetGuid() == id).GetProperty("details").ValueKind);
    }

    [Fact]
    public async Task Bad_details_are_refused_with_a_code_and_change_nothing()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var id = await CreateBlueprint(owner, "Detaljer");
        await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", new { prepMinutes = 10, materials = new object[] { new { id = "paper" } } }, Ct);

        async Task<string?> Code(object body)
        {
            var response = await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", body, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return (await Json(response)).GetProperty("code").GetString();
        }

        Assert.Equal("blueprint.details.material.unknown", await Code(new { materials = new object[] { new { id = "unobtainium" } } }));
        Assert.Equal("blueprint.details.age.invalid", await Code(new { ageMin = 12, ageMax = 8 }));
        Assert.Equal("blueprint.details.prep.invalid", await Code(new { prepMinutes = -1 }));
        Assert.Equal("blueprint.details.materials.invalid", await Code(new { materials = new object[] { new { id = "paper" }, new { id = "paper" } } }));
        Assert.Equal("blueprint.details.materials.invalid", await Code(new { materials = new object[] { new { id = "paper", quantity = 0 } } }));

        var kept = (await Json(await owner.GetAsync($"/api/blueprints/{id}", Ct))).GetProperty("details");
        Assert.Equal(10, kept.GetProperty("prepMinutes").GetInt32());
        Assert.Equal("paper", kept.GetProperty("materials")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Details_are_in_the_planned_language_of_the_error()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var id = await CreateBlueprint(owner, "Sprog");

        var response = await owner.PutAsJsonAsync($"/api/blueprints/{id}/details", new { materials = new object[] { new { id = "unobtainium" } } }, Ct);

        Assert.Contains("unobtainium", (await Json(response)).GetProperty("detail").GetString());
    }

    // ---- A blueprint based on another ----

    [Fact]
    public async Task A_blueprint_can_be_based_on_a_public_one_as_a_someonesPrivatecopy_with_its_content_and_details()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var other = await factory.CreateAuthorClientAsync("Other");
        var (source, _) = await ChartBlueprint(owner);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/blueprints/{source}/details", new
        {
            ageMin = 8, ageMax = 14, prepMinutes = 25, materials = new object[] { new { id = "paper", quantity = 2 } },
        }, Ct)).StatusCode);
        await Publish(owner, source);

        var response = await other.PostAsJsonAsync("/api/blueprints", new { title = "Min udgave", language = "da", blueprintId = source }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var copy = await Json(response);
        var copyId = copy.GetProperty("id").GetGuid();
        Assert.Equal("Min udgave", copy.GetProperty("title").GetString());
        Assert.Equal(1, copy.GetProperty("scenes").GetArrayLength());
        Assert.NotEqual(source, copyId);
        Assert.False(copy.GetProperty("isPublic").GetBoolean());
        Assert.True(copy.GetProperty("mine").GetBoolean());
        Assert.Equal(25, copy.GetProperty("details").GetProperty("prepMinutes").GetInt32());
        Assert.Single(copy.GetProperty("items").EnumerateArray());

        // It is a copy: changing it leaves the original alone, and it shows in the author's own list only.
        await Put(other, $"/api/blueprints/{copyId}/items", "[]");
        Assert.Single((await Json(await owner.GetAsync($"/api/blueprints/{source}", Ct))).GetProperty("items").EnumerateArray());
        Assert.DoesNotContain(await List(owner, "?scope=mine"), b => b.GetProperty("id").GetGuid() == copyId);
        Assert.Contains(await List(other, "?scope=mine"), b => b.GetProperty("id").GetGuid() == copyId);
    }

    [Fact]
    public async Task A_blueprint_can_be_based_on_the_authors_own_someonesPrivateone()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var (source, _) = await ChartBlueprint(owner);

        var response = await owner.PostAsJsonAsync("/api/blueprints", new { title = "Kopi", blueprintId = source }, Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, (await Json(response)).GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task A_blueprint_cannot_be_based_on_someone_elses_someonesPrivateone_or_a_missing_one_or_a_hunt()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (source, _) = await ChartBlueprint(owner);
        var hunt = await CreateHunt(owner);

        var someonesPrivate = await stranger.PostAsJsonAsync("/api/blueprints", new { title = "Spion", blueprintId = source }, Ct);
        var missing = await stranger.PostAsJsonAsync("/api/blueprints", new { title = "Spion", blueprintId = Guid.NewGuid() }, Ct);
        var aHunt = await owner.PostAsJsonAsync("/api/blueprints", new { title = "Jagt", blueprintId = hunt }, Ct);

        // The same answer for a private one and a missing one, so ids cannot be probed.
        Assert.Equal(HttpStatusCode.NotFound, someonesPrivate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, aHunt.StatusCode);
        // Nothing was left behind by the refused requests.
        Assert.DoesNotContain(await List(stranger, "?scope=mine"), b => b.GetProperty("title").GetString() == "Spion");
    }

    // ---- Merging a scene ----

    [Fact]
    public async Task A_scene_of_a_public_blueprint_is_merged_into_a_scene_of_my_hunt()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (source, chart) = await ChartBlueprint(owner);
        await Publish(owner, source);
        var hunt = await CreateHunt(stranger);
        var target = await AddScene(stranger, "/api/hunts", hunt, "Entre");
        await Put(stranger, $"/api/hunts/{hunt}/scenes/{target}/blocks", """[ { "id": "own", "type": "text", "config": { "text": "mine" } } ]""");

        var response = await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{target}/merge", new { blueprintId = source, sceneId = chart }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var merged = await Json(response);
        var scene = merged.GetProperty("plan").GetProperty("scenes").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == target);
        Assert.Equal(["own", "gate"], scene.GetProperty("blocks").EnumerateArray().Select(b => b.GetProperty("id").GetString()).ToArray());
        Assert.Equal("handout", scene.GetProperty("setupBlocks")[0].GetProperty("section").GetString());
        Assert.Equal("Entre", scene.GetProperty("title").GetString());
        Assert.Contains(merged.GetProperty("leftOut").EnumerateArray(), l => l.GetProperty("id").GetString() == "elsewhere" && l.GetProperty("kind").GetString() == "rule");
        Assert.Equal(["key"], merged.GetProperty("plan").GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()).ToArray());

        // It is saved, and the blueprint is as it was.
        var again = await Json(await stranger.GetAsync($"/api/hunts/{hunt}", Ct));
        Assert.Equal(2, again.GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
        var original = await Json(await owner.GetAsync($"/api/blueprints/{source}", Ct));
        Assert.Equal(1, original.GetProperty("scenes").GetArrayLength());
        Assert.Equal(1, original.GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task A_scene_can_be_merged_into_a_blueprint_too_and_ones_own_someonesPrivateblueprint_is_a_valid_source()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var (source, chart) = await ChartBlueprint(owner);
        var target = await CreateBlueprint(owner, "Mål");
        var scene = await AddScene(owner, "/api/blueprints", target, "Her");

        var response = await owner.PostAsJsonAsync($"/api/blueprints/{target}/scenes/{scene}/merge", new { blueprintId = source, sceneId = chart }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, (await Json(response)).GetProperty("plan").GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task Someone_elses_someonesPrivateblueprint_cannot_be_merged_and_looks_like_a_missing_one()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (secret, chart) = await ChartBlueprint(owner);
        var hunt = await CreateHunt(stranger);
        var target = await AddScene(stranger, "/api/hunts", hunt, "Entre");

        var foreign = await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{target}/merge", new { blueprintId = secret, sceneId = chart }, Ct);
        var missing = await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{target}/merge", new { blueprintId = Guid.NewGuid(), sceneId = chart }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        // Same answer apart from the trace id of the request.
        Assert.Equal((await Json(foreign)).GetProperty("code").GetString(), (await Json(missing)).GetProperty("code").GetString());
        Assert.Equal("blueprint.not-found", (await Json(missing)).GetProperty("code").GetString());
        Assert.Equal(0, (await Json(await stranger.GetAsync($"/api/hunts/{hunt}", Ct))).GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task Nobody_can_merge_into_someone_elses_plan()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (source, chart) = await ChartBlueprint(owner);
        await Publish(owner, source);
        var hunt = await CreateHunt(owner);
        var target = await AddScene(owner, "/api/hunts", hunt, "Entre");
        var publicTarget = await CreateBlueprint(owner, "Offentligt mål");
        var publicScene = await AddScene(owner, "/api/blueprints", publicTarget, "Her");
        await Publish(owner, publicTarget);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{target}/merge", new { blueprintId = source, sceneId = chart }, Ct)).StatusCode);
        // Public means readable, not changeable.
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/blueprints/{publicTarget}/scenes/{publicScene}/merge", new { blueprintId = source, sceneId = chart }, Ct)).StatusCode);
        // A hunt id is not found under the blueprint path.
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"/api/blueprints/{hunt}/scenes/{target}/merge", new { blueprintId = source, sceneId = chart }, Ct)).StatusCode);
        Assert.Equal(0, (await Json(await owner.GetAsync($"/api/hunts/{hunt}", Ct))).GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task A_scene_that_is_not_in_the_blueprint_or_the_plan_is_refused_and_changes_nothing()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var (source, chart) = await ChartBlueprint(owner);
        var hunt = await CreateHunt(owner);
        var target = await AddScene(owner, "/api/hunts", hunt, "Entre");

        var noSourceScene = await owner.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{target}/merge", new { blueprintId = source, sceneId = Guid.NewGuid() }, Ct);
        var noTarget = await owner.PostAsJsonAsync($"/api/hunts/{hunt}/scenes/{Guid.NewGuid()}/merge", new { blueprintId = source, sceneId = chart }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, noSourceScene.StatusCode);
        Assert.Equal("scene.not-found", (await Json(noSourceScene)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, noTarget.StatusCode);
        Assert.Equal(0, (await Json(await owner.GetAsync($"/api/hunts/{hunt}", Ct))).GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task The_handout_section_is_accepted_over_the_api_and_an_unknown_section_is_refused()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var hunt = await CreateHunt(owner);
        var scene = await AddScene(owner, "/api/hunts", hunt, "Entre");
        var url = $"/api/hunts/{hunt}/scenes/{scene}/setup-blocks";

        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsync(url, Body(
            """[ { "id": "h", "section": "handout", "type": "text", "config": { "text": "Sheet" } } ]"""), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsync(url, Body(
            """[ { "id": "h", "section": "poster", "type": "text", "config": { "text": "Sheet" } } ]"""), Ct)).StatusCode);
    }
}

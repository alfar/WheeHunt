using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The built-in recipes are public blueprints, put in the database by <c>db/recipe-blueprints.sql</c>. These tests run that
/// script itself: that it loads, that every author can list, read and add what it makes but only its owner can change it, and
/// that someone else's private blueprint stays hidden.
/// </summary>
public class RecipeBlueprintApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<System.Text.Json.JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static string ScriptPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "db", "recipe-blueprints.sql");
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException("db/recipe-blueprints.sql was not found above the test folder.");
    }

    /// <summary>
    /// Runs the script as psql would, with the owner variable replaced by the author's id. With <paramref name="reset"/> the
    /// public blueprints an earlier test loaded are removed first, so every test starts with the recipes owned by its own author.
    /// </summary>
    private async Task LoadScriptAsync(Guid owner, bool reset = true)
    {
        var sql = (await File.ReadAllTextAsync(ScriptPath(), Ct)).Replace(":'owner'::uuid", $"'{owner}'::uuid");
        Assert.DoesNotContain(":'owner'", sql);
        if (reset) sql = "DELETE FROM plans WHERE \"IsPublic\" = TRUE;\n" + sql;

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>();
        var connection = db.Database.GetDbConnection();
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

    private static async Task<Guid> UserId(HttpClient client) =>
        (await Json(await client.GetAsync("/api/auth/me", Ct))).GetProperty("userId").GetGuid();

    private static async Task<List<System.Text.Json.JsonElement>> Recipes(HttpClient client) =>
        (await Json(await client.GetAsync("/api/blueprints", Ct))).EnumerateArray()
            .Where(b => b.GetProperty("isPublic").GetBoolean()).ToList();

    // Every test loads the script for its own author; running it again is harmless (it leaves existing rows alone), which a
    // test of its own checks.
    private async Task<(HttpClient Owner, HttpClient Stranger)> Loaded()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        await LoadScriptAsync(await UserId(owner));
        return (owner, await factory.CreateAuthorClientAsync("Stranger"));
    }

    [Fact]
    public async Task The_script_makes_every_recipe_a_public_blueprint_in_both_languages()
    {
        var (_, stranger) = await Loaded();

        var recipes = await Recipes(stranger);

        Assert.True(recipes.Count >= 20, $"expected at least 20 public blueprints, found {recipes.Count}");
        Assert.Equal(recipes.Count / 2, recipes.Count(r => r.GetProperty("language").GetString() == "da"));
        Assert.Equal(recipes.Count / 2, recipes.Count(r => r.GetProperty("language").GetString() == "en"));
        Assert.All(recipes, r =>
        {
            Assert.False(r.GetProperty("mine").GetBoolean()); // the stranger owns none of them
            Assert.Equal(1, r.GetProperty("sceneCount").GetInt32());
            Assert.True(r.GetProperty("recipe").GetProperty("prepMinutes").GetInt32() > 0);
            Assert.NotEmpty(r.GetProperty("recipe").GetProperty("materials").EnumerateArray());
        });
        var box = recipes.Single(r => r.GetProperty("title").GetString() == "Padlocked box");
        Assert.Equal("code-word", box.GetProperty("recipe").GetProperty("yields").GetString());
        Assert.Contains(recipes, r => r.GetProperty("title").GetString() == "Aflåst kasse");
    }

    [Fact]
    public async Task Running_the_script_again_changes_nothing()
    {
        var (owner, stranger) = await Loaded();
        var before = (await Recipes(stranger)).Count;

        await LoadScriptAsync(await UserId(owner), reset: false);

        Assert.Equal(before, (await Recipes(stranger)).Count);
    }

    [Fact]
    public async Task Another_author_can_read_a_public_blueprint_but_not_change_or_delete_it()
    {
        var (owner, stranger) = await Loaded();
        var box = (await Recipes(stranger)).First(r => r.GetProperty("title").GetString() == "Padlocked box");
        var id = box.GetProperty("id").GetGuid();
        var scene = (await Json(await stranger.GetAsync($"/api/blueprints/{id}", Ct)));
        var sceneId = scene.GetProperty("scenes")[0].GetProperty("id").GetGuid();

        Assert.True(scene.GetProperty("isPublic").GetBoolean());
        Assert.False(scene.GetProperty("mine").GetBoolean());
        Assert.True(scene.GetProperty("scenes")[0].GetProperty("setupBlocks").GetArrayLength() >= 4);
        Assert.Equal(HttpStatusCode.OK, (await stranger.GetAsync($"/api/blueprints/{id}/validation", Ct)).StatusCode);

        // Everything that changes it is the owner's alone, and says "not found" like any plan that is not yours.
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/blueprints/{id}", new { title = "Mine now" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/blueprints/{id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsync(
            $"/api/blueprints/{id}/scenes/{sceneId}/setup-blocks", new StringContent("[]", Encoding.UTF8, "application/json"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/blueprints/{id}/entry-exit", new { entrySceneId = (Guid?)null, exitSceneId = (Guid?)null }, Ct)).StatusCode);
        Assert.Equal("Padlocked box", (await Json(await owner.GetAsync($"/api/blueprints/{id}", Ct))).GetProperty("title").GetString());
    }

    [Fact]
    public async Task The_owner_edits_a_recipe_in_the_normal_editor_endpoints()
    {
        var (owner, stranger) = await Loaded();
        var mine = (await Recipes(owner)).First(r => r.GetProperty("title").GetString() == "Padlocked box");
        var id = mine.GetProperty("id").GetGuid();

        Assert.True(mine.GetProperty("mine").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/blueprints/{id}", new { title = "Padlocked chest", language = "en" }, Ct)).StatusCode);

        // The change is the owner's own; everyone else sees it, and it is still public.
        var seen = (await Recipes(stranger)).Single(r => r.GetProperty("id").GetGuid() == id);
        Assert.Equal("Padlocked chest", seen.GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_private_blueprint_of_someone_else_stays_hidden()
    {
        var (owner, stranger) = await Loaded();
        var secret = (await Json(await owner.PostAsJsonAsync("/api/blueprints", new { title = "Private plan", language = "da" }, Ct))).GetProperty("id").GetGuid();
        var hunt = (await Json(await stranger.PostAsJsonAsync("/api/hunts", new { title = "Min jagt", language = "da" }, Ct))).GetProperty("id").GetGuid();

        var list = await Json(await stranger.GetAsync("/api/blueprints", Ct));
        Assert.DoesNotContain(list.EnumerateArray(), b => b.GetProperty("id").GetGuid() == secret);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/blueprints/{secret}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = secret }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync("/api/hunts", new { title = "Fra", blueprintId = secret }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Anonymous_visitors_cannot_list_or_read_public_blueprints()
    {
        var (_, stranger) = await Loaded();
        var id = (await Recipes(stranger))[0].GetProperty("id").GetGuid();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/blueprints", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/blueprints/{id}", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_recipe_is_added_to_a_hunt_as_a_scene_and_the_same_one_can_be_added_again()
    {
        var (_, stranger) = await Loaded();
        var box = (await Recipes(stranger)).First(r => r.GetProperty("title").GetString() == "Padlocked box");
        var hunt = (await Json(await stranger.PostAsJsonAsync("/api/hunts", new { title = "Min jagt", language = "da" }, Ct))).GetProperty("id").GetGuid();

        var first = await Json(await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = box.GetProperty("id").GetGuid() }, Ct));
        var second = await Json(await stranger.PostAsJsonAsync($"/api/hunts/{hunt}/blueprints", new { blueprintId = box.GetProperty("id").GetGuid() }, Ct));

        // A physical scene to connect, with the parent's instructions, and nothing for the players.
        var scenes = second.GetProperty("hunt").GetProperty("scenes").EnumerateArray().ToList();
        Assert.Equal(2, scenes.Count);
        Assert.All(scenes, s =>
        {
            Assert.Equal("Physical", s.GetProperty("medium").GetString());
            Assert.Equal(0, s.GetProperty("blocks").GetArrayLength());
            Assert.Contains(s.GetProperty("setupBlocks").EnumerateArray(), b => b.GetProperty("section").GetString() == "runbook");
        });
        Assert.NotEqual(first.GetProperty("entrySceneId").GetGuid(), second.GetProperty("entrySceneId").GetGuid());
        Assert.Equal(first.GetProperty("entrySceneId").GetGuid(), first.GetProperty("exitSceneId").GetGuid()); // one scene is both ends

        // The hunt has its own copy: the public blueprint is unchanged.
        var original = await Json(await stranger.GetAsync($"/api/blueprints/{box.GetProperty("id").GetGuid()}", Ct));
        Assert.Equal(1, original.GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task A_hunt_can_start_as_a_copy_of_a_recipe()
    {
        var (_, stranger) = await Loaded();
        var box = (await Recipes(stranger)).First(r => r.GetProperty("title").GetString() == "Padlocked box");

        var hunt = await Json(await stranger.PostAsJsonAsync("/api/hunts", new { title = "Fra opskrift", blueprintId = box.GetProperty("id").GetGuid() }, Ct));

        Assert.Equal("hunt", hunt.GetProperty("kind").GetString());
        Assert.Equal(1, hunt.GetProperty("scenes").GetArrayLength());
        Assert.False(hunt.GetProperty("isPublic").GetBoolean());
    }
}

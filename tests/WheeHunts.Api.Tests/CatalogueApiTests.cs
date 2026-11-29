using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The material and recipe catalogue, and the parent-only setup blocks of a Scene: who may read and change them,
/// and that none of it ever reaches a player's phone.
/// </summary>
public class CatalogueApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static async Task<HttpResponseMessage> Get(HttpClient client, string url, string? language = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (language is not null) request.Headers.AcceptLanguage.ParseAdd(language);
        return await client.SendAsync(request, Ct);
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string url, object body, string? language = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (language is not null) request.Headers.AcceptLanguage.ParseAdd(language);
        return await client.SendAsync(request, Ct);
    }

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static async Task<(Guid Blueprint, Guid Scene)> BlueprintWithPhysicalScene(HttpClient author)
    {
        var blueprint = (await Json(await author.PostAsJsonAsync("/api/blueprints", new { title = "Jagt", language = "da" }, Ct))).GetProperty("id").GetGuid();
        var scene = (await Json(await author.PostAsJsonAsync(
            $"/api/blueprints/{blueprint}/scenes", new { title = "Kassen", medium = "Physical" }, Ct))).GetProperty("id").GetGuid();
        return (blueprint, scene);
    }

    private static async Task<JsonElement> SetupBlocksOf(HttpClient author, Guid blueprint, Guid scene)
    {
        var bp = await Json(await author.GetAsync($"/api/blueprints/{blueprint}", Ct));
        return bp.GetProperty("scenes").EnumerateArray().Single(s => s.GetProperty("id").GetGuid() == scene).GetProperty("setupBlocks");
    }

    // --- reading the catalogue ------------------------------------------------------------------------------

    [Theory]
    [InlineData("/api/catalogue/materials")]
    [InlineData("/api/catalogue/recipes")]
    [InlineData("/api/catalogue/recipes/padlocked-box")]
    public async Task The_catalogue_needs_a_signed_in_author(string url)
    {
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url, Ct)).StatusCode);
    }

    [Fact]
    public async Task The_catalogue_is_loaded_from_the_shipped_files()
    {
        var author = await factory.CreateAuthorClientAsync();

        var recipes = await Json(await Get(author, "/api/catalogue/recipes"));
        var materials = await Json(await Get(author, "/api/catalogue/materials"));

        Assert.True(recipes.GetArrayLength() >= 10);
        Assert.True(materials.GetArrayLength() > 0);
        var box = recipes.EnumerateArray().Single(r => r.GetProperty("id").GetString() == "padlocked-box");
        Assert.Equal("code-word", box.GetProperty("yields").GetString());
        Assert.Contains(box.GetProperty("materials").EnumerateArray(), m => m.GetProperty("id").GetString() == "padlock-3-digit");
    }

    [Fact]
    public async Task Names_come_in_danish_by_default_and_in_english_on_request()
    {
        var author = await factory.CreateAuthorClientAsync();

        var da = await Json(await Get(author, "/api/catalogue/recipes/padlocked-box"));
        var en = await Json(await Get(author, "/api/catalogue/recipes/padlocked-box", "en"));

        Assert.Equal("Aflåst kasse", da.GetProperty("recipe").GetProperty("name").GetString());
        Assert.Equal("Padlocked box", en.GetProperty("recipe").GetProperty("name").GetString());
        Assert.Contains("Læg skatten", da.GetProperty("blocks")[0].GetProperty("config").GetProperty("text").GetString());
        Assert.Contains("Put the treasure", en.GetProperty("blocks")[0].GetProperty("config").GetProperty("text").GetString());
    }

    [Fact]
    public async Task An_unknown_recipe_is_a_localised_404()
    {
        var author = await factory.CreateAuthorClientAsync();

        var response = await Get(author, "/api/catalogue/recipes/no-such-thing", "en");
        var problem = await Json(response);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("catalogue.recipe.not-found", problem.GetProperty("code").GetString());
        Assert.Equal("The recipe does not exist in the catalogue.", problem.GetProperty("detail").GetString());
    }

    // --- adding a recipe to a scene -------------------------------------------------------------------------

    [Fact]
    public async Task A_recipe_is_copied_into_the_scene_and_the_author_can_add_it_again()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);
        var url = $"/api/blueprints/{blueprint}/scenes/{scene}/recipes";

        var first = await Post(author, url, new { recipeId = "padlocked-box" }, "en");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var second = await Post(author, url, new { recipeId = "padlocked-box", language = "da" });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var blocks = (await SetupBlocksOf(author, blueprint, scene)).EnumerateArray().ToList();
        var ids = blocks.Select(b => b.GetProperty("id").GetString()).ToList();
        Assert.Equal(8, blocks.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains(blocks, b => b.GetProperty("section").GetString() == "runbook");
        Assert.Contains("Put the treasure", blocks[0].GetProperty("config").GetProperty("text").GetString());
        Assert.Contains("Læg skatten", blocks[4].GetProperty("config").GetProperty("text").GetString());

        // Nothing was added to what players see.
        var bp = await Json(await author.GetAsync($"/api/blueprints/{blueprint}", Ct));
        Assert.Equal(0, bp.GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task The_language_of_the_request_picks_the_recipe_text_when_none_is_given()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        await Post(author, $"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { recipeId = "padlocked-box" }, "en");

        var first = (await SetupBlocksOf(author, blueprint, scene))[0].GetProperty("config").GetProperty("text").GetString();
        Assert.Contains("Put the treasure", first);
    }

    [Fact]
    public async Task Adding_an_unknown_recipe_or_to_an_unknown_scene_is_rejected_and_changes_nothing()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        var unknownRecipe = await Post(author, $"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { recipeId = "nope" });
        var unknownScene = await Post(author, $"/api/blueprints/{blueprint}/scenes/{Guid.NewGuid()}/recipes", new { recipeId = "padlocked-box" });

        Assert.Equal(HttpStatusCode.NotFound, unknownRecipe.StatusCode);
        Assert.Equal("catalogue.recipe.not-found", (await Json(unknownRecipe)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, unknownScene.StatusCode); // as for every other scene operation
        Assert.Equal("scene.not-found", (await Json(unknownScene)).GetProperty("code").GetString());
        Assert.Equal(0, (await SetupBlocksOf(author, blueprint, scene)).GetArrayLength());
    }

    [Fact]
    public async Task A_missing_recipe_id_is_a_404_and_not_a_server_error()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        var response = await Post(author, $"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Only_the_owner_can_read_or_change_the_setup_blocks_of_a_blueprint()
    {
        var owner = await factory.CreateAuthorClientAsync("Owner");
        var stranger = await factory.CreateAuthorClientAsync("Stranger");
        var (blueprint, scene) = await BlueprintWithPhysicalScene(owner);
        using var anonymous = factory.CreateClient();
        const string block = """[ { "id": "a", "section": "setup", "type": "text", "config": { "text": "Secret plan" } } ]""";
        await Put(owner, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", block);

        var read = await stranger.GetAsync($"/api/blueprints/{blueprint}", Ct);
        var add = await Post(stranger, $"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { recipeId = "padlocked-box" });
        var replace = await Put(stranger, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", "[]");
        var anonymousAdd = await Post(anonymous, $"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { recipeId = "padlocked-box" });
        var anonymousReplace = await Put(anonymous, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", "[]");

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, add.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, replace.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousAdd.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousReplace.StatusCode);
        Assert.Equal(1, (await SetupBlocksOf(owner, blueprint, scene)).GetArrayLength());
    }

    // --- replacing the setup blocks -------------------------------------------------------------------------

    [Fact]
    public async Task The_author_replaces_setup_blocks_and_they_persist()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        var response = await Put(author, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", """
            [ { "id": "build", "section": "setup", "type": "text", "config": { "text": "Bor et hul" } },
              { "id": "relock", "section": "reset", "type": "text", "config": { "text": "Sæt låsen" } } ]
            """);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var blocks = await SetupBlocksOf(author, blueprint, scene);
        Assert.Equal(["setup", "reset"], blocks.EnumerateArray().Select(b => b.GetProperty("section").GetString()));
    }

    [Theory]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "code-word", "config": { "answer": "x" } } ]""", "rules.not-allowed", "$[0].type")]
    [InlineData("""[ { "id": "a", "section": "party", "type": "text", "config": { "text": "x" } } ]""", "rules.invalid-value", "$[0].section")]
    [InlineData("""[ { "id": "a", "type": "text", "config": { "text": "x" } } ]""", "rules.missing-property", "$[0].section")]
    [InlineData("""[ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" }, "visibleWhen": { "type": "state" } } ]""", "rules.unknown-property", "$[0].visibleWhen")]
    [InlineData("""{ "id": "a" }""", "rules.expected-array", "$")]
    public async Task Invalid_setup_blocks_are_a_400_with_the_code_and_the_path(string blocks, string code, string path)
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        var response = await Put(author, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", blocks);
        var problem = await Json(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(path, problem.GetProperty("parameters").GetProperty("path").GetString());
        Assert.Equal(0, (await SetupBlocksOf(author, blueprint, scene)).GetArrayLength());
    }

    // --- the boundary: nothing here reaches a player --------------------------------------------------------

    [Fact]
    public async Task Players_never_see_setup_blocks()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        const string marker = "PARENTS-ONLY-MARKER";
        await s.PutOk($"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/setup-blocks", $$"""
            [ { "id": "ladder", "section": "runbook", "type": "text", "config": { "text": "{{marker}} the code is JULEAND" } } ]
            """);
        Assert.Equal(HttpStatusCode.OK, (await s.Post(
            $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/recipes", new { recipeId = "padlocked-box", language = "en" })).StatusCode);
        await s.StartSession();
        var phone = await s.JoinAsync();

        var joined = await (await phone.View()).Content.ReadAsStringAsync(Ct);
        var opened = await (await phone.Open(s.HallCard)).Content.ReadAsStringAsync(Ct);
        var view = await (await phone.View()).Content.ReadAsStringAsync(Ct);

        foreach (var body in new[] { joined, opened, view })
        {
            Assert.DoesNotContain(marker, body);
            Assert.DoesNotContain("Put the treasure", body);
            Assert.DoesNotContain("setupBlocks", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("runbook", body, StringComparison.OrdinalIgnoreCase);
        }

        // The scene itself still plays as before.
        Assert.Contains("Velkommen", view);
    }
}

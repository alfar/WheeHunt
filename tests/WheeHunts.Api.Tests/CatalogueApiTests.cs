using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The material catalogue, and the parent-only setup blocks of a Scene: who may read and change them, and that none of it
/// ever reaches a player's phone. (Recipes are public blueprints; see <see cref="RecipeBlueprintApiTests"/>.)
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

    [Fact]
    public async Task The_catalogue_needs_a_signed_in_author()
    {
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/catalogue/materials", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_catalogue_is_loaded_from_the_shipped_files_and_named_in_the_request_language()
    {
        var author = await factory.CreateAuthorClientAsync();

        var da = await Json(await Get(author, "/api/catalogue/materials"));
        var en = await Json(await Get(author, "/api/catalogue/materials", "en"));

        Assert.True(da.GetArrayLength() > 0);
        var padlock = da.EnumerateArray().Single(m => m.GetProperty("id").GetString() == "padlock-3-digit");
        var padlockEn = en.EnumerateArray().Single(m => m.GetProperty("id").GetString() == "padlock-3-digit");
        Assert.NotEqual(padlock.GetProperty("name").GetString(), padlockEn.GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_old_recipe_endpoints_are_gone()
    {
        var author = await factory.CreateAuthorClientAsync();
        var (blueprint, scene) = await BlueprintWithPhysicalScene(author);

        Assert.Equal(HttpStatusCode.NotFound, (await author.GetAsync("/api/catalogue/recipes", Ct)).StatusCode);
        var add = await author.PostAsJsonAsync($"/api/blueprints/{blueprint}/scenes/{scene}/recipes", new { recipeId = "padlocked-box" }, Ct);
        Assert.Contains(add.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed }); // the address is still a route for other verbs
        Assert.Equal(0, (await SetupBlocksOf(author, blueprint, scene)).GetArrayLength());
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
        var replace = await Put(stranger, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", "[]");
        var anonymousReplace = await Put(anonymous, $"/api/blueprints/{blueprint}/scenes/{scene}/setup-blocks", "[]");

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, replace.StatusCode);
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
        await s.PutOk($"/api/hunts/{s.HuntId}/scenes/{s.HallId}/setup-blocks", $$"""
            [ { "id": "ladder", "section": "runbook", "type": "text", "config": { "text": "{{marker}} the code is JULEAND" } } ]
            """);
        await s.StartSession();
        var phone = await s.JoinAsync();

        var joined = await (await phone.View()).Content.ReadAsStringAsync(Ct);
        var opened = await (await phone.Open(s.HallCard)).Content.ReadAsStringAsync(Ct);
        var view = await (await phone.View()).Content.ReadAsStringAsync(Ct);

        foreach (var body in new[] { joined, opened, view })
        {
            Assert.DoesNotContain(marker, body);
            Assert.DoesNotContain("setupBlocks", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("runbook", body, StringComparison.OrdinalIgnoreCase);
        }

        // The scene itself still plays as before.
        Assert.Contains("Velkommen", view);
    }
}

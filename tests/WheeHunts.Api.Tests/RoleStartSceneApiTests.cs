using System.Net;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Roles that start in a scene, through the real API: what an author may save, who a phone can be at the start,
/// and how the default role reaches a real one in play.
/// </summary>
public class RoleStartSceneApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static Task<HttpResponseMessage> PutRoles(PlayScenario s, string json) =>
        Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/characters", json);

    private static Task<HttpResponseMessage> PutHall(PlayScenario s, string blocks) =>
        Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks", blocks);

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private const string Picker = """[ { "id": "pick", "type": "character-picker", "config": {} } ]""";

    // --- saving ---

    [Fact]
    public async Task A_role_can_start_in_a_scene_of_the_plan_and_the_blueprint_says_so()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutRoles(s, $$"""[ { "id": "thief", "name": "Tyven", "startScene": "{{s.BoxId}}" } ]""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(s.BoxId.ToString(), (await Body(response)).GetProperty("characters")[0].GetProperty("startScene").GetString());
    }

    [Fact]
    public async Task A_start_scene_must_be_a_scene_of_this_plan_and_team_is_reserved()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var elsewhere = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutRoles(s, """[ { "id": "keep", "name": "Kept" } ]""")).StatusCode);

        foreach (var (role, path) in new[]
        {
            ($$"""{ "id": "a", "name": "A", "startScene": "{{elsewhere.HallId}}" }""", "$[0].startScene"),
            ($$"""{ "id": "a", "name": "A", "startScene": "{{Guid.NewGuid()}}" }""", "$[0].startScene"),
            ("""{ "id": "team", "name": "Holdet" }""", "$[0].id"),
        })
        {
            var response = await PutRoles(s, $"[ {role} ]");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await Body(response);
            Assert.Equal("rules.invalid-value", body.GetProperty("code").GetString());
            Assert.Equal(path, body.GetProperty("parameters").GetProperty("path").GetString());
        }

        var read = await Body(await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct));
        Assert.Equal(["keep"], read.GetProperty("characters").EnumerateArray().Select(c => c.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Removing_the_scene_a_role_starts_in_makes_it_start_nowhere()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutRoles(s, $$"""[ { "id": "thief", "name": "Tyven", "startScene": "{{s.BoxId}}" } ]""")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/blueprints/{s.BlueprintId}/scenes/{s.BoxId}", Ct)).StatusCode);

        var thief = (await Body(await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct))).GetProperty("characters")[0];
        Assert.False(thief.TryGetProperty("startScene", out _));
        Assert.Equal("Tyven", thief.GetProperty("name").GetString());
    }

    // --- at the start of a game ---

    [Fact]
    public async Task A_phone_with_a_choice_is_offered_only_the_roles_that_start_nowhere_and_is_refused_the_others()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutRoles(s, $$"""
            [ { "id": "a", "name": "A" }, { "id": "b", "name": "B", "startScene": "{{s.BoxId}}" }, { "id": "c", "name": "C" } ]
            """)).StatusCode);
        await s.StartSession();
        var phone = await s.JoinAsync();

        var view = await phone.CurrentView();
        var refused = await phone.Choose("b");

        Assert.Equal(["a", "c"], view.GetProperty("characters").EnumerateArray().Select(c => c.GetProperty("id").GetString()));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("play.character.elsewhere", (await Body(refused)).GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Null, (await phone.CurrentView()).GetProperty("character").ValueKind);
        (await phone.Choose("a")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Swapping_out_of_the_shared_default_role_puts_its_items_on_the_floor_for_everyone()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutRoles(s, $$"""
            [ { "id": "thief", "name": "Tyven", "startScene": "{{s.HallId}}" }, { "id": "priest", "name": "Præsten", "startScene": "{{s.BoxId}}" } ]
            """)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutHall(s, Picker)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/items", """
            [ { "id": "rope", "name": "Rebet", "start": [ { "character": "team", "count": 2 } ] } ]
            """)).StatusCode);
        await s.StartSession();
        var leaving = await s.JoinAsync();
        var staying = await s.JoinAsync();
        (await leaving.Open(s.HallCard)).EnsureSuccessStatusCode();
        (await staying.Open(s.HallCard)).EnsureSuccessStatusCode();
        Assert.Equal(2, (await staying.CurrentView()).GetProperty("inventory")[0].GetProperty("count").GetInt32()); // the team shares it

        (await leaving.Choose("thief")).EnsureSuccessStatusCode();

        var view = await staying.CurrentView();
        Assert.Equal(0, view.GetProperty("inventory").GetArrayLength());
        Assert.Equal(2, view.GetProperty("sceneItems")[0].GetProperty("count").GetInt32());
        Assert.Equal(0, (await leaving.CurrentView()).GetProperty("inventory").GetArrayLength()); // the thief's own inventory
        (await leaving.Take("rope")).EnsureSuccessStatusCode();
        Assert.Equal(1, (await leaving.CurrentView()).GetProperty("inventory")[0].GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task When_every_role_starts_in_a_scene_the_phone_is_the_default_role_until_it_picks_one_in_play()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutRoles(s, $$"""
            [ { "id": "thief", "name": "Tyven", "startScene": "{{s.HallId}}" }, { "id": "priest", "name": "Præsten", "startScene": "{{s.BoxId}}" } ]
            """)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutHall(s, Picker)).StatusCode);
        await s.StartSession();
        var phone = await s.JoinAsync();

        var start = await phone.CurrentView();
        Assert.Equal("team", start.GetProperty("character").GetProperty("id").GetString());
        Assert.Equal("Holdet", start.GetProperty("character").GetProperty("name").GetString());
        Assert.Equal(0, start.GetProperty("characters").GetArrayLength()); // nothing to pick at the start

        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();
        var picker = (await phone.CurrentView()).GetProperty("scene").GetProperty("blocks")[0].GetProperty("content");
        var offered = picker.GetProperty("characters").EnumerateArray().Select(c => c.GetProperty("id").GetString()).Order().ToArray();
        Assert.Equal(["team", "thief"], offered); // the priest is in the box

        Assert.Equal(HttpStatusCode.Conflict, (await phone.Choose("priest")).StatusCode);
        (await phone.Choose("thief")).EnsureSuccessStatusCode();
        var after = await phone.CurrentView();
        Assert.Equal("thief", after.GetProperty("character").GetProperty("id").GetString());
        Assert.Equal(s.HallId.ToString(), after.GetProperty("scene").GetProperty("id").GetString());

        // And there is no way back to the default role.
        Assert.Equal(HttpStatusCode.BadRequest, (await phone.Choose("team")).StatusCode);
    }
}

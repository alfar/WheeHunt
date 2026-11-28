using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Api.Tests;

public class BlueprintApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private static Guid NewAuthor() => Guid.NewGuid();

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        var value = await response.Content.ReadFromJsonAsync<T>(Json, TestContext.Current.CancellationToken);
        return value ?? throw new InvalidOperationException("Empty response body.");
    }

    private static async Task<BlueprintDto> CreateBlueprint(HttpClient client, string title = "Julejagt")
    {
        var response = await client.PostAsJsonAsync("/api/blueprints", new BlueprintRequest(title, null, "da"), Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await Read<BlueprintDto>(response);
    }

    private static async Task<SceneDto> AddScene(
        HttpClient client, Guid blueprintId, string title, SceneMedium medium = SceneMedium.Virtual)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/blueprints/{blueprintId}/scenes", new SceneRequest(title, null, medium, null), Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await Read<SceneDto>(response);
    }

    [Fact]
    public async Task Requests_without_an_author_are_rejected()
    {
        using var anonymous = factory.CreateClient();

        var response = await anonymous.GetAsync("/api/blueprints", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Created_blueprint_can_be_read_back_and_listed()
    {
        using var client = factory.CreateClientFor(NewAuthor());

        var created = await CreateBlueprint(client, "  Julejagt 2026  ");

        var fetched = await Read<BlueprintDto>(await client.GetAsync($"/api/blueprints/{created.Id}", TestContext.Current.CancellationToken));
        Assert.Equal("Julejagt 2026", fetched.Title);
        Assert.Equal("da", fetched.Language);

        var list = await Read<List<BlueprintSummaryDto>>(await client.GetAsync("/api/blueprints", TestContext.Current.CancellationToken));
        Assert.Contains(list, b => b.Id == created.Id && b.SceneCount == 0);
    }

    [Fact]
    public async Task An_author_cannot_see_or_change_someone_elses_blueprint()
    {
        using var owner = factory.CreateClientFor(NewAuthor());
        using var other = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(owner);

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/api/blueprints/{blueprint.Id}", new BlueprintRequest("x", null, null), Json, TestContext.Current.CancellationToken))
            .StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken)).StatusCode);

        var otherList = await Read<List<BlueprintSummaryDto>>(await other.GetAsync("/api/blueprints", TestContext.Current.CancellationToken));
        Assert.DoesNotContain(otherList, b => b.Id == blueprint.Id);
    }

    [Fact]
    public async Task A_violated_domain_rule_returns_400_with_a_stable_code()
    {
        using var client = factory.CreateClientFor(NewAuthor());

        var response = await client.PostAsJsonAsync("/api/blueprints", new BlueprintRequest("   ", null, null), Json, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("blueprint.title.required", problem.RootElement.GetProperty("code").GetString());
    }

    private static async Task<JsonElement> TooLongTitleProblem(HttpClient client, string? acceptLanguage)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/blueprints")
        {
            Content = JsonContent.Create(new BlueprintRequest(new string('x', Blueprint.MaxTitleLength + 1), null, null), options: Json),
        };
        if (acceptLanguage is not null) request.Headers.Add("Accept-Language", acceptLanguage);

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
    }

    [Fact]
    public async Task Domain_errors_are_in_danish_by_default()
    {
        using var client = factory.CreateClientFor(NewAuthor());

        var problem = await TooLongTitleProblem(client, acceptLanguage: null);

        Assert.Equal("Titlen må højst være på 200 tegn.", problem.GetProperty("detail").GetString());
        Assert.Equal("En regel blev brudt.", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Domain_errors_follow_the_accept_language_header()
    {
        using var client = factory.CreateClientFor(NewAuthor());

        var problem = await TooLongTitleProblem(client, "en-GB,en;q=0.9");

        Assert.Equal("The title must be at most 200 characters.", problem.GetProperty("detail").GetString());
        Assert.Equal("blueprint.title.too-long", problem.GetProperty("code").GetString());
        Assert.Equal(200, problem.GetProperty("parameters").GetProperty("max").GetInt32());
    }

    [Fact]
    public async Task An_unsupported_accept_language_falls_back_to_danish()
    {
        using var client = factory.CreateClientFor(NewAuthor());

        var problem = await TooLongTitleProblem(client, "fr-FR");

        Assert.Equal("Titlen må højst være på 200 tegn.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Scenes_and_connections_persist_across_requests()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        var hall = await AddScene(client, blueprint.Id, "Hallen");
        var piano = await AddScene(client, blueprint.Id, "Klaveret", SceneMedium.Physical);

        var connectResponse = await client.PostAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/connections", new ConnectionRequest(hall.Id, piano.Id, true), Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, connectResponse.StatusCode);

        var fetched = await Read<BlueprintDto>(await client.GetAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken));
        Assert.Equal(2, fetched.Scenes.Count);
        Assert.Equal(hall.Id, fetched.StartSceneId);
        Assert.Contains(fetched.Scenes, s => s.Id == piano.Id && s.Medium == SceneMedium.Physical);
        var connection = Assert.Single(fetched.Connections);
        Assert.Equal(hall.Id, connection.FromSceneId);
        Assert.Equal(piano.Id, connection.ToSceneId);
        Assert.True(connection.Enforced);
    }

    [Fact]
    public async Task Scene_medium_is_serialised_as_text()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        await AddScene(client, blueprint.Id, "Klaveret", SceneMedium.Physical);

        var raw = await client.GetStringAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken);

        Assert.Contains("\"Physical\"", raw);
    }

    [Fact]
    public async Task Updating_a_scene_and_a_connection_persists()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        var a = await AddScene(client, blueprint.Id, "A");
        var b = await AddScene(client, blueprint.Id, "B");
        var connection = await Read<ConnectionDto>(await client.PostAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/connections", new ConnectionRequest(a.Id, b.Id, false), Json, TestContext.Current.CancellationToken));

        var sceneResponse = await client.PutAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/scenes/{b.Id}",
            new SceneRequest("Nyt navn", "Beskrivelse", SceneMedium.Hybrid, "Køkkenet"),
            Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, sceneResponse.StatusCode);

        var enforcedResponse = await client.PutAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/connections/{connection.Id}", new ConnectionEnforcedRequest(true), Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, enforcedResponse.StatusCode);

        var startResponse = await client.PutAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/start-scene", new StartSceneRequest(b.Id), Json, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);

        var fetched = await Read<BlueprintDto>(await client.GetAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken));
        var updated = Assert.Single(fetched.Scenes, s => s.Id == b.Id);
        Assert.Equal("Nyt navn", updated.Title);
        Assert.Equal("Køkkenet", updated.Place);
        Assert.Equal(SceneMedium.Hybrid, updated.Medium);
        Assert.True(Assert.Single(fetched.Connections).Enforced);
        Assert.Equal(b.Id, fetched.StartSceneId);
    }

    [Fact]
    public async Task Removing_a_scene_removes_its_connections()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        var a = await AddScene(client, blueprint.Id, "A");
        var b = await AddScene(client, blueprint.Id, "B");
        await client.PostAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/connections", new ConnectionRequest(a.Id, b.Id, false), Json, TestContext.Current.CancellationToken);

        var response = await client.DeleteAsync($"/api/blueprints/{blueprint.Id}/scenes/{a.Id}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var fetched = await Read<BlueprintDto>(await client.GetAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken));
        Assert.Single(fetched.Scenes);
        Assert.Empty(fetched.Connections);
        Assert.Equal(b.Id, fetched.StartSceneId);
    }

    [Fact]
    public async Task Duplicate_and_self_connections_are_rejected()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        var a = await AddScene(client, blueprint.Id, "A");
        var b = await AddScene(client, blueprint.Id, "B");
        var url = $"/api/blueprints/{blueprint.Id}/connections";
        await client.PostAsJsonAsync(url, new ConnectionRequest(a.Id, b.Id, false), Json, TestContext.Current.CancellationToken);

        var duplicate = await client.PostAsJsonAsync(url, new ConnectionRequest(a.Id, b.Id, false), Json, TestContext.Current.CancellationToken);
        var self = await client.PostAsJsonAsync(url, new ConnectionRequest(a.Id, a.Id, false), Json, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, self.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_blueprint_removes_it_with_its_scenes_and_connections()
    {
        using var client = factory.CreateClientFor(NewAuthor());
        var blueprint = await CreateBlueprint(client);
        var a = await AddScene(client, blueprint.Id, "A");
        var b = await AddScene(client, blueprint.Id, "B");
        await client.PostAsJsonAsync(
            $"/api/blueprints/{blueprint.Id}/connections", new ConnectionRequest(a.Id, b.Id, false), Json, TestContext.Current.CancellationToken);

        var response = await client.DeleteAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/blueprints/{blueprint.Id}", TestContext.Current.CancellationToken)).StatusCode);
    }
}

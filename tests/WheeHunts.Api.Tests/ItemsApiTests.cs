using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Media.Domain.Services;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Item definitions and the status blocks through the real API: who may set them, that icons follow the same
/// public-image rule as blocks, what a phone is given, and that the sweep keeps an icon that only an item uses.
/// </summary>
public class ItemsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<Guid> Upload(HttpClient client, string visibility = "public")
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(MediaTestImages.Png(60, 40)), "file", "photo.png");
        form.Add(new StringContent(visibility), "visibility");
        var response = await client.PostAsync("/api/media", form, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static Task<HttpResponseMessage> PutItems(PlayScenario s, string json) =>
        Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/items", json);

    private static Task<HttpResponseMessage> PutHall(PlayScenario s, string blocks) =>
        Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks", blocks);

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private const string Gate = """{ "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } }""";

    private static string Icon(Guid media) => $$"""{ "kind": "asset", "mediaId": "{{media}}" }""";

    // --- who may set them, and what ---

    [Fact]
    public async Task An_author_sets_item_definitions_and_they_come_back_on_the_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);

        var response = await PutItems(s, $$"""[ { "id": "nøgle", "name": "Nøglen", "description": "Åbner kassen.", "icon": {{Icon(image)}} } ]""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = (await Body(response)).GetProperty("items")[0];
        Assert.Equal("Nøglen", item.GetProperty("name").GetString());
        Assert.Equal(image.ToString(), item.GetProperty("icon").GetProperty("mediaId").GetString());

        var read = await Body(await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct));
        Assert.Equal("nøgle", read.GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Bad_items_are_refused_with_a_code_and_the_path_and_change_nothing()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, """[ { "id": "a", "name": "Kept" } ]""")).StatusCode);

        var response = await PutItems(s, """[ { "id": "b", "name": "B" }, { "id": "b", "name": "C" } ]""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Body(response);
        Assert.Equal("rules.duplicate-id", body.GetProperty("code").GetString());
        Assert.Equal("$[1].id", body.GetProperty("parameters").GetProperty("path").GetString());
        var read = await Body(await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct));
        Assert.Equal(["a"], read.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()));
    }

    [Fact]
    public async Task Another_author_cannot_set_the_items_of_my_blueprint_and_a_visitor_is_not_let_in()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var other = await factory.CreateAuthorClientAsync("Someone Else");

        var stranger = await Put(other, $"/api/blueprints/{s.BlueprintId}/items", """[ { "id": "a", "name": "Mine now" } ]""");
        using var anonymous = factory.CreateClient();
        var visitor = await Put(anonymous, $"/api/blueprints/{s.BlueprintId}/items", "[]");

        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, visitor.StatusCode);
        var read = await Body(await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct));
        Assert.Equal(0, read.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task An_icon_must_be_a_public_image_that_exists()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var mine = await Upload(s.Parent, "private");

        foreach (var id in new[] { mine, Guid.NewGuid() })
        {
            var response = await PutItems(s, $$"""[ { "id": "a", "name": "A", "icon": {{Icon(id)}} } ]""");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("blueprint.media.unavailable", (await Body(response)).GetProperty("code").GetString());
        }
    }

    // --- what a phone gets ---

    [Fact]
    public async Task A_phone_sees_the_name_and_icon_of_an_item_in_its_inventory_block_and_never_an_asset_id()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, $$"""[ { "id": "nøgle", "name": "Nøglen", "description": "Glimter.", "icon": {{Icon(image)}} } ]""")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutHall(s,
            $$"""[ {{Gate}}, { "id": "floor", "type": "room-items", "config": {} }, { "id": "bag", "type": "inventory", "config": {} } ]""")).StatusCode);
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();
        (await phone.Attempt("gate", PlayScenario.Answer)).EnsureSuccessStatusCode(); // puts the key on the floor
        (await phone.Take("nøgle")).EnsureSuccessStatusCode();

        var response = await phone.View();
        var text = await response.Content.ReadAsStringAsync(Ct);
        var view = JsonDocument.Parse(text).RootElement;

        var bag = view.GetProperty("scene").GetProperty("blocks").EnumerateArray().Single(b => b.GetProperty("id").GetString() == "bag");
        var shown = bag.GetProperty("content").GetProperty("items")[0];
        Assert.Equal("Nøglen", shown.GetProperty("name").GetString());
        Assert.Equal("Glimter.", shown.GetProperty("description").GetString());
        Assert.Equal($"/api/media/{image}/display", shown.GetProperty("icon").GetProperty("url").GetString());
        // The same icon in the plain inventory of the view has an address too.
        Assert.Equal($"/api/media/{image}/display", view.GetProperty("inventory")[0].GetProperty("icon").GetProperty("url").GetString());
        Assert.DoesNotContain("mediaId", text);
    }

    // --- sweeping ---

    private async Task<int> Sweep()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediaService>().SweepAsync(TimeSpan.Zero, Ct);
    }

    private static async Task<HttpStatusCode> Status(HttpClient owner, Guid image) =>
        (await owner.GetAsync($"/api/media/{image}/display", Ct)).StatusCode;

    [Fact]
    public async Task The_sweep_keeps_an_icon_that_only_an_item_uses_and_removes_it_once_the_item_is_gone()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var icon = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, $$"""[ { "id": "a", "name": "A", "icon": {{Icon(icon)}} } ]""")).StatusCode);

        await Sweep();
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, icon));

        // It cannot be deleted by hand while the item uses it either.
        Assert.Equal(HttpStatusCode.Conflict, (await s.Parent.DeleteAsync($"/api/media/{icon}", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, "[]")).StatusCode);
        await Sweep();
        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, icon));
    }

    [Fact]
    public async Task A_running_game_keeps_the_icon_even_after_the_item_is_removed_from_the_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var icon = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, $$"""[ { "id": "a", "name": "A", "icon": {{Icon(icon)}} } ]""")).StatusCode);
        await s.StartSession();

        Assert.Equal(HttpStatusCode.OK, (await PutItems(s, "[]")).StatusCode);
        await Sweep();

        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, icon)); // the session snapshot still refers to it
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Media.Domain.Services;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Containers (box, columns) through the real API: what the author may save, what a phone is given from inside a
/// container, and that the images in one are never swept away while a scene or a running game uses them.
/// </summary>
public class ContainerBlocksApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string WhenOpen = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";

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

    private static Task<HttpResponseMessage> PutBlocks(PlayScenario s, Guid sceneId, string json) =>
        s.Parent.PutAsync(
            $"/api/hunts/{s.HuntId}/scenes/{sceneId}/blocks",
            new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static string Gate() =>
        $$"""{ "id": "gate", "type": "code-word", "config": { "answer": "{{PlayScenario.Answer}}", "prompt": "Hvilket ord?" } }""";

    private static string Image(string id, Guid media) =>
        $$"""{ "id": "{{id}}", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{media}}" }, "alt": "Et billede" } }""";

    private static string Box(string id, string inner, string? visibleWhen = null) =>
        $$"""{ "id": "{{id}}", "type": "box", "config": { "title": "Kassen" }{{(visibleWhen is null ? "" : ", \"visibleWhen\": " + visibleWhen)}}, "children": { "default": [ {{inner}} ] } }""";

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private async Task<Phone> StartAndJoin(PlayScenario s)
    {
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();
        return phone;
    }

    private static JsonElement TopBlock(JsonElement view, string id) =>
        view.GetProperty("scene").GetProperty("blocks").EnumerateArray().Single(b => b.GetProperty("id").GetString() == id);

    // --- saving ---

    [Fact]
    public async Task Nested_blocks_are_saved_and_come_back_with_their_children()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutBlocks(s, s.HallId, $$"""
            [ { "id": "cols", "type": "columns", "config": {}, "children": {
                  "left": [ { "id": "t1", "type": "text", "config": { "text": "Venstre" } } ],
                  "right": [ {{Box("kasse", Gate())}} ] } } ]
            """);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cols = (await Body(response)).GetProperty("blocks")[0];
        Assert.Equal("t1", cols.GetProperty("children").GetProperty("left")[0].GetProperty("id").GetString());
        var kasse = cols.GetProperty("children").GetProperty("right")[0];
        Assert.Equal("gate", kasse.GetProperty("children").GetProperty("default")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task Bad_nesting_is_refused_with_a_code_and_the_path_and_changes_nothing()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutBlocks(s, s.HallId, $$"""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "left": [] } } ]
            """);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Body(response);
        Assert.Equal("rules.invalid-value", body.GetProperty("code").GetString());
        Assert.Equal("$[0].children.left", body.GetProperty("parameters").GetProperty("path").GetString());

        var phone = await StartAndJoin(s);
        Assert.DoesNotContain("wrap", Phone.BlockIds(await phone.CurrentView()));
    }

    [Fact]
    public async Task A_block_id_inside_a_container_cannot_be_reused_in_another_scene()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $"[ {Box("kasse", Gate())} ]")).StatusCode);

        var clash = await PutBlocks(s, s.BoxId, $"[ {Gate()} ]"); // "gate" now lives inside the box in the hall

        Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);
        Assert.Equal("rules.duplicate-id", (await Body(clash)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_private_image_inside_a_container_is_refused_in_a_blueprint_like_one_at_the_top_level()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var mine = await Upload(s.Parent, "private");
        var (blueprint, scene) = await s.NewBlueprintWithScene();

        var response = await s.Parent.PutAsync(
            $"/api/blueprints/{blueprint}/scenes/{scene}/blocks",
            new StringContent($"[ {Box("kasse", Image("pic", mine))} ]", Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("blueprint.media.unavailable", (await Body(response)).GetProperty("code").GetString());
    }

    // --- what a phone gets ---

    [Fact]
    public async Task A_phone_gets_an_address_for_an_image_inside_a_container_and_never_its_id()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $$"""
            [ { "id": "cols", "type": "columns", "config": {}, "children": {
                  "left": [ {{Box("kasse", Image("pic", image))}} ] } } ]
            """)).StatusCode);
        var phone = await StartAndJoin(s);

        var response = await phone.View();
        var text = await response.Content.ReadAsStringAsync(Ct);
        var view = JsonDocument.Parse(text).RootElement;

        var kasse = TopBlock(view, "cols").GetProperty("children").GetProperty("left")[0];
        var pic = kasse.GetProperty("children").GetProperty("default")[0].GetProperty("content").GetProperty("image");
        Assert.Equal($"/api/media/{image}/display", pic.GetProperty("url").GetString());
        Assert.False(pic.TryGetProperty("mediaId", out _));
        Assert.DoesNotContain("mediaId", text); // the address carries the id of a public image, but no reference does
    }

    [Fact]
    public async Task A_hidden_container_gives_the_phone_nothing_from_inside_it_and_its_puzzle_cannot_be_tried()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var secret = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $$"""
            [ {{Gate()}},
              {{Box("kasse", Image("pic", secret) + ", " + """{ "id": "inner", "type": "code-word", "config": { "answer": "SESAM" } }""", WhenOpen)}} ]
            """)).StatusCode);
        var phone = await StartAndJoin(s);

        var body = await (await phone.View()).Content.ReadAsStringAsync(Ct);

        Assert.DoesNotContain("kasse", body);
        Assert.DoesNotContain("inner", body);
        Assert.DoesNotContain(secret.ToString(), body);
        var tried = await phone.Attempt("inner", "sesam");
        Assert.Equal(HttpStatusCode.Conflict, tried.StatusCode);
        Assert.Equal("play.puzzle.not-here", (await Body(tried)).GetProperty("code").GetString());

        // The gate is solved, so the rule opens the container and the puzzle inside it can now be answered.
        // (The fixture's rules set hunt/open when the puzzle "gate" is solved.)
        (await phone.Attempt("gate", PlayScenario.Answer)).EnsureSuccessStatusCode();
        var after = await phone.CurrentView();
        Assert.Equal("inner", TopBlock(after, "kasse").GetProperty("children").GetProperty("default")[1].GetProperty("id").GetString());
        var solved = await phone.Attempt("inner", "sesam");
        solved.EnsureSuccessStatusCode();
    }

    // --- sweeping ---

    private async Task<int> Sweep(TimeSpan grace)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediaService>().SweepAsync(grace, Ct);
    }

    private static async Task<HttpStatusCode> Status(HttpClient owner, Guid image) =>
        (await owner.GetAsync($"/api/media/{image}/display", Ct)).StatusCode;

    [Fact]
    public async Task The_sweep_keeps_an_image_inside_a_container_for_the_scene_and_for_a_running_game()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        var unused = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $"[ {Box("kasse", Box("indre", Image("pic", image)))} ]")).StatusCode);

        // The scene refers to it, nested two levels down.
        await Sweep(TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, image));
        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, unused));

        // A game starts, then the author removes the container: the game still holds its own copy.
        await s.StartSession();
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, "[]")).StatusCode);
        await Sweep(TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, image));
    }

    [Fact]
    public async Task The_sweep_removes_a_container_image_once_nothing_refers_to_it()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $"[ {Box("kasse", Image("pic", image))} ]")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, "[]")).StatusCode);
        await Sweep(TimeSpan.Zero);

        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, image));
    }
}

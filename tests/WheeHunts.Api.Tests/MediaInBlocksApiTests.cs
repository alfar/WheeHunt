using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Media.Domain.Assets;
using Media.Domain.Services;
using Media.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Uploaded images used by blocks, through real Blueprints and running games: who may attach an image, what a
/// player's phone is given and when, and what the sweep may delete.
/// </summary>
public class MediaInBlocksApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Uploads an image. Public by default, because a Blueprint's blocks may only use public images.</summary>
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

    private static Task<HttpResponseMessage> PutBlocks(PlayScenario s, Guid sceneId, string json, string kind = "blocks") =>
        s.Parent.PutAsync(
            $"/api/hunts/{s.HuntId}/scenes/{sceneId}/{kind}",
            new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static string Image(string id, Guid media, string? visibleWhen = null) =>
        $$"""{ "id": "{{id}}", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{media}}" }, "alt": "Et billede" }{{(visibleWhen is null ? "" : ", \"visibleWhen\": " + visibleWhen)}} }""";

    private const string WhenOpen = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";

    private static string Gate() =>
        $$"""{ "id": "gate", "type": "code-word", "config": { "answer": "{{PlayScenario.Answer}}", "prompt": "Hvilket ord?" } }""";

    private static async Task<string> ErrorCode(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.GetProperty("code").GetString()!;
    }

    private static JsonElement[] Blocks(JsonElement view) =>
        view.GetProperty("scene").GetProperty("blocks").EnumerateArray().ToArray();

    private static JsonElement Block(JsonElement view, string id) =>
        Blocks(view).Single(b => b.GetProperty("id").GetString() == id);

    // --- attaching images to blocks ---

    [Fact]
    public async Task An_author_can_put_their_own_uploaded_image_in_a_block_and_a_setup_block()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);

        var blocks = await PutBlocks(s, s.HallId, $"[ {Image("picture", image)} ]");
        var setup = await PutBlocks(s, s.HallId, $$"""
            [ { "id": "step", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{image}}" }, "alt": "Hullet" } } ]
            """, "setup-blocks");

        Assert.Equal(HttpStatusCode.OK, blocks.StatusCode);
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
    }

    [Fact]
    public async Task Another_authors_public_image_can_be_used_which_is_how_a_copy_keeps_the_originals_images()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        var theirs = await Upload(other);

        var blocks = await PutBlocks(s, s.HallId, $"[ {Image("picture", theirs)} ]");

        Assert.Equal(HttpStatusCode.OK, blocks.StatusCode);

        // Moving it to another scene (removed first, added again) works too, which needs no special rule.
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, "[]")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.BoxId, $"[ {Image("picture", theirs)} ]")).StatusCode);
    }

    [Fact]
    public async Task A_private_image_and_an_unknown_one_are_refused_in_a_blueprint_for_blocks_and_setup_blocks()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var mine = await Upload(s.Parent, visibility: "private"); // even the author's own private image
        var (blueprint, scene) = await s.NewBlueprintWithScene();

        foreach (var id in new[] { mine, Guid.NewGuid() })
        {
            var blocks = await PutToBlueprint(s, blueprint, scene, $"[ {Image("picture", id)} ]");
            Assert.Equal(HttpStatusCode.BadRequest, blocks.StatusCode);
            Assert.Equal("blueprint.media.unavailable", await ErrorCode(blocks));

            var setup = await PutToBlueprint(s, blueprint, scene, $$"""
                [ { "id": "step", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{id}}" }, "alt": "x" } } ]
                """, "setup-blocks");
            Assert.Equal(HttpStatusCode.BadRequest, setup.StatusCode);
            Assert.Equal("blueprint.media.unavailable", await ErrorCode(setup));
        }

        // Nothing was saved.
        var saved = PlayScenario.Json(await s.Parent.GetAsync($"/api/blueprints/{blueprint}", Ct));
        Assert.Equal(0, (await saved).GetProperty("scenes")[0].GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task A_hint_card_with_a_private_image_is_refused_in_a_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var mine = await Upload(s.Parent, visibility: "private");
        var (blueprint, scene) = await s.NewBlueprintWithScene();

        var response = await PutToBlueprint(s, blueprint, scene, $$"""
            [ { "id": "hint", "type": "hint-card", "config": { "text": "x", "image": { "kind": "asset", "mediaId": "{{mine}}" }, "imageAlt": "y" } } ]
            """);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("blueprint.media.unavailable", await ErrorCode(response));
    }

    private static Task<HttpResponseMessage> PutToBlueprint(PlayScenario s, Guid blueprint, Guid scene, string json, string kind = "blocks") =>
        s.Parent.PutAsync(
            $"/api/blueprints/{blueprint}/scenes/{scene}/{kind}",
            new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    // --- what the player's phone gets ---

    private async Task<Phone> StartAndJoin(PlayScenario s)
    {
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();
        return phone;
    }

    [Fact]
    public async Task A_phone_is_given_an_image_only_once_the_game_has_revealed_it_and_never_its_id()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var hint = await Upload(s.Parent);
        var secret = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $$"""
            [ { "id": "intro", "type": "hint-card", "config": { "text": "Kig", "image": { "kind": "asset", "mediaId": "{{hint}}" }, "imageAlt": "En gryde" } },
              {{Gate()}},
              {{Image("picture", secret, WhenOpen)}} ]
            """)).StatusCode);
        var phone = await StartAndJoin(s);

        // Before the gate opens: the visible hint image has an address; the hidden image is not in the view at all.
        var before = await phone.View();
        var beforeBody = await before.Content.ReadAsStringAsync(Ct);
        var beforeView = JsonDocument.Parse(beforeBody).RootElement;
        var hintImage = Block(beforeView, "intro").GetProperty("content").GetProperty("image");
        Assert.Equal($"/api/media/{hint}/display", hintImage.GetProperty("url").GetString());
        Assert.False(hintImage.TryGetProperty("mediaId", out _)); // the phone never sees an asset id
        Assert.DoesNotContain("picture", Phone.BlockIds(beforeView));
        Assert.DoesNotContain(secret.ToString(), beforeBody);

        // The gate opens: the picture appears with its address and no id.
        var solved = await phone.Attempt("gate", PlayScenario.Answer);
        solved.EnsureSuccessStatusCode();
        var afterView = (await PlayScenario.Json(solved)).GetProperty("view");
        var pictureContent = Block(afterView, "picture").GetProperty("content");
        var picture = pictureContent.GetProperty("image");
        Assert.Equal($"/api/media/{secret}/display", picture.GetProperty("url").GetString());
        Assert.False(picture.TryGetProperty("mediaId", out _));
        Assert.Equal("Et billede", pictureContent.GetProperty("alt").GetString());

        // A public image is served to anyone, and for good.
        using var anonymous = factory.CreateClient();
        var fetched = await anonymous.GetAsync(picture.GetProperty("url").GetString(), Ct);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("image/webp", fetched.Content.Headers.ContentType?.MediaType);
        Assert.Equal("public, max-age=31536000, immutable", fetched.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task A_private_image_in_a_game_is_given_a_signed_address_that_only_works_with_its_signature()
    {
        // A hunt may hold the author's private photos; they are shown to the phones of one game and proves the signing path end to end.
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent, visibility: "private");
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $"[ {Image("picture", image)} ]")).StatusCode);

        var phone = await StartAndJoin(s);
        var view = await phone.CurrentView();

        var url = Block(view, "picture").GetProperty("content").GetProperty("image").GetProperty("url").GetString()!;
        Assert.StartsWith($"/api/media/{image}/display?exp=", url);
        Assert.Contains("&sig=", url);

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(url, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync($"/api/media/{image}/display", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_poll_still_answers_not_modified_when_the_view_holds_images()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $"[ {Image("picture", image)} ]")).StatusCode);
        var phone = await StartAndJoin(s);

        var first = await phone.View();
        var etag = first.Headers.ETag!.ToString();

        // The address does not change between polls, so the body, and so the ETag, is the same.
        using var again = new HttpRequestMessage(HttpMethod.Get, "/api/play/session");
        again.Headers.TryAddWithoutValidation("If-None-Match", etag);
        var second = await phone.Client.SendAsync(again, Ct);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task An_image_that_no_longer_exists_does_not_break_the_game()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await PutBlocks(s, s.HallId, $$"""
            [ { "id": "intro", "type": "text", "config": { "text": "Hej" } }, {{Image("picture", image)}} ]
            """)).StatusCode);
        var phone = await StartAndJoin(s);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<MediaContext>().Assets
                .Where(a => a.Id == MediaId.From(image)).ExecuteDeleteAsync(Ct);
        }

        var response = await phone.View();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = Block(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement, "picture").GetProperty("content");
        Assert.Equal(JsonValueKind.Null, content.GetProperty("image").GetProperty("url").ValueKind);
        Assert.Equal("Et billede", content.GetProperty("alt").GetString());
    }

    // --- deleting and sweeping ---

    [Fact]
    public async Task An_image_a_scene_uses_cannot_be_deleted_until_it_is_removed_from_the_scene()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        await PutBlocks(s, s.HallId, $"[ {Image("picture", image)} ]");

        var blocked = await s.Parent.DeleteAsync($"/api/media/{image}", Ct);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("media.in-use", await ErrorCode(blocked));

        await PutBlocks(s, s.HallId, "[]");
        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/media/{image}", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_sweep_deletes_only_old_images_that_nothing_refers_to()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var inBlocks = await Upload(s.Parent);
        var inSetup = await Upload(s.Parent);
        var inRunningGame = await Upload(s.Parent);
        var unused = await Upload(s.Parent);

        await PutBlocks(s, s.HallId, $"[ {Image("a", inBlocks)}, {Image("b", inRunningGame)} ]");
        await PutBlocks(s, s.HallId, $$"""
            [ { "id": "step", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{inSetup}}" }, "alt": "x" } } ]
            """, "setup-blocks");
        await s.StartSession(); // the game keeps its own copy of the content, including the image in "b"

        // The author then drops that image from the Blueprint. The running game still needs it.
        await PutBlocks(s, s.HallId, $"[ {Image("a", inBlocks)} ]");

        // Too young to touch, whatever refers to it.
        Assert.Equal(0, await Sweep(TimeSpan.FromHours(24)));
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, unused));

        await Sweep(TimeSpan.Zero);

        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, unused));
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, inBlocks));
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, inSetup));
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, inRunningGame));
    }

    [Fact]
    public async Task The_sweep_removes_an_image_once_the_scene_drops_it_and_no_game_has_it()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var image = await Upload(s.Parent);
        await PutBlocks(s, s.HallId, $"[ {Image("a", image)} ]");

        await Sweep(TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, image));

        await PutBlocks(s, s.HallId, "[]");
        await Sweep(TimeSpan.Zero);
        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, image));
    }

    private async Task<int> Sweep(TimeSpan grace)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediaService>().SweepAsync(grace, Ct);
    }

    private static async Task<HttpStatusCode> Status(HttpClient owner, Guid image) =>
        (await owner.GetAsync($"/api/media/{image}/display", Ct)).StatusCode;
}

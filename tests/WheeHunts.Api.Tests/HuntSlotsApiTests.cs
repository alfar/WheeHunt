using System.Net;
using System.Text;
using System.Text.Json;
using Media.Domain.Services;
using Microsoft.Extensions.DependencyInjection;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Picture slots through the real API: a Hunt gets a private photo per slot of its plan. Only a private image of the
/// Hunt's owner is accepted, the photo reaches phones only as a signed short-lived address, the plan itself never holds
/// it, and it is kept for as long as the Hunt or a running game uses it.
/// </summary>
public class HuntSlotsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string ToolBlock =
        """[ { "id": "tool", "type": "image", "config": { "image": { "kind": "slot", "slot": "screwdriver" }, "alt": "Skruetrækkeren" } } ]""";

    private static async Task<Guid> Upload(HttpClient client, string visibility = "private")
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(MediaTestImages.Png(60, 40)), "file", "photo.png");
        form.Add(new StringContent(visibility), "visibility");
        var response = await client.PostAsync("/api/media", form, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static string SlotUrl(PlayScenario s, string slot = "screwdriver") => $"/api/hunts/{s.HuntId}/slots/{slot}";

    private static Task<HttpResponseMessage> SetPhoto(HttpClient client, PlayScenario s, Guid media, string slot = "screwdriver") =>
        Put(client, SlotUrl(s, slot), $$"""{ "mediaId": "{{media}}" }""");

    private async Task<PlayScenario> WithToolSlot(bool startSession = false)
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks", ToolBlock)).StatusCode);
        if (startSession) await s.StartSession();
        return s;
    }

    private static async Task<JsonElement> GetHunt(PlayScenario s) =>
        await Body(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));

    private static async Task<string> ErrorCode(HttpResponseMessage response) =>
        (await Body(response)).GetProperty("code").GetString()!;

    // --- what the hunt shows ---

    [Fact]
    public async Task A_hunt_lists_the_slots_of_its_plan_and_says_which_have_no_photo()
    {
        var s = await WithToolSlot();

        var hunt = await GetHunt(s);

        var slot = Assert.Single(hunt.GetProperty("slots").EnumerateArray());
        Assert.Equal("screwdriver", slot.GetProperty("slot").GetString());
        Assert.Equal(JsonValueKind.Null, slot.GetProperty("mediaId").ValueKind);
        var issue = Assert.Single(hunt.GetProperty("issues").EnumerateArray());
        Assert.Equal(("hunt.slot.missing", "screwdriver"), (issue.GetProperty("code").GetString(), issue.GetProperty("subject").GetString()));
    }

    [Fact]
    public async Task A_plan_without_slots_gives_a_hunt_with_none_and_no_issues()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var hunt = await GetHunt(s);

        Assert.Equal(0, hunt.GetProperty("slots").GetArrayLength());
        Assert.Equal(0, hunt.GetProperty("issues").GetArrayLength());
    }

    // --- setting a photo ---

    [Fact]
    public async Task The_owner_sets_a_private_photo_and_the_hunt_shows_it_and_stops_asking()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);

        var response = await SetPhoto(s.Parent, s, photo);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var hunt = await Body(response);
        Assert.Equal(photo.ToString(), hunt.GetProperty("slots")[0].GetProperty("mediaId").GetString());
        Assert.Equal(0, hunt.GetProperty("issues").GetArrayLength());
        Assert.Equal(photo.ToString(), (await GetHunt(s)).GetProperty("slots")[0].GetProperty("mediaId").GetString());
    }

    [Fact]
    public async Task A_photo_that_is_public_someone_elses_or_missing_is_refused_with_the_same_answer()
    {
        var s = await WithToolSlot();
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        var theirs = await Upload(other);
        var publicOne = await Upload(s.Parent, "public");

        foreach (var media in new[] { theirs, publicOne, Guid.NewGuid() })
        {
            var response = await SetPhoto(s.Parent, s, media);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("hunt.slot.photo-unavailable", await ErrorCode(response));
        }

        Assert.Equal(JsonValueKind.Null, (await GetHunt(s)).GetProperty("slots")[0].GetProperty("mediaId").ValueKind);
    }

    [Fact]
    public async Task A_slot_the_plan_does_not_use_is_not_found()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);

        var response = await SetPhoto(s.Parent, s, photo, slot: "nothing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("hunt.slot.unknown", await ErrorCode(response));
        Assert.Equal(HttpStatusCode.NotFound, (await s.Parent.DeleteAsync(SlotUrl(s, "nothing"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Another_author_cannot_set_clear_or_see_the_photos_of_my_hunt()
    {
        var s = await WithToolSlot();
        var mine = await Upload(s.Parent);
        Assert.Equal(HttpStatusCode.OK, (await SetPhoto(s.Parent, s, mine)).StatusCode);
        using var other = await factory.CreateAuthorClientAsync("Someone Else");
        var theirs = await Upload(other);

        Assert.Equal(HttpStatusCode.NotFound, (await SetPhoto(other, s, theirs)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(SlotUrl(s), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/hunts/{s.HuntId}", Ct)).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await SetPhoto(anonymous, s, mine)).StatusCode);
        Assert.Equal(mine.ToString(), (await GetHunt(s)).GetProperty("slots")[0].GetProperty("mediaId").GetString());
    }

    [Fact]
    public async Task A_photo_can_be_replaced_and_cleared_and_clearing_twice_is_fine()
    {
        var s = await WithToolSlot();
        var first = await Upload(s.Parent);
        var second = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, first);

        var replaced = await Body(await SetPhoto(s.Parent, s, second));
        Assert.Equal(second.ToString(), replaced.GetProperty("slots")[0].GetProperty("mediaId").GetString());

        var cleared = await s.Parent.DeleteAsync(SlotUrl(s), Ct);
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await Body(cleared)).GetProperty("slots")[0].GetProperty("mediaId").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await s.Parent.DeleteAsync(SlotUrl(s), Ct)).StatusCode);
    }

    // --- the plan and the phones ---

    [Fact]
    public async Task The_plan_never_holds_the_photo_it_only_names_the_slot()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, photo);

        var text = await (await s.Parent.GetAsync($"/api/blueprints/{s.BlueprintId}", Ct)).Content.ReadAsStringAsync(Ct);

        Assert.Contains("\"slot\":\"screwdriver\"", text);
        Assert.DoesNotContain(photo.ToString(), text);
    }

    [Fact]
    public async Task A_phone_gets_the_photo_as_a_signed_address_that_only_works_with_its_signature()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, photo);
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();

        var text = await (await phone.View()).Content.ReadAsStringAsync(Ct);
        var image = JsonDocument.Parse(text).RootElement.GetProperty("scene").GetProperty("blocks")[0].GetProperty("content").GetProperty("image");

        var url = image.GetProperty("url").GetString()!;
        Assert.StartsWith($"/api/media/{photo}/display?exp=", url);
        Assert.Contains("&sig=", url);
        Assert.DoesNotContain("mediaId", text);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(url, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync($"/api/media/{photo}/display", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_phone_sees_no_image_for_a_slot_that_has_no_photo_and_the_game_still_works()
    {
        var s = await WithToolSlot(startSession: true);
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();

        var content = (await phone.CurrentView()).GetProperty("scene").GetProperty("blocks")[0].GetProperty("content");

        Assert.Equal(JsonValueKind.Null, content.GetProperty("image").ValueKind);
        Assert.Equal("Skruetrækkeren", content.GetProperty("alt").GetString());
    }

    [Fact]
    public async Task A_game_keeps_the_photo_it_started_with_when_the_parent_swaps_it_later()
    {
        var s = await WithToolSlot();
        var first = await Upload(s.Parent);
        var second = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, first);
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();

        await SetPhoto(s.Parent, s, second);

        var url = (await phone.CurrentView()).GetProperty("scene").GetProperty("blocks")[0].GetProperty("content").GetProperty("image").GetProperty("url").GetString()!;
        Assert.StartsWith($"/api/media/{first}/display", url);
    }

    // --- keeping and sweeping ---

    private async Task<int> Sweep()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediaService>().SweepAsync(TimeSpan.Zero, Ct);
    }

    private static async Task<HttpStatusCode> Status(HttpClient owner, Guid image) =>
        (await owner.GetAsync($"/api/media/{image}/display", Ct)).StatusCode;

    [Fact]
    public async Task A_photo_a_hunt_uses_cannot_be_deleted_or_swept_until_it_is_cleared()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, photo);

        var blocked = await s.Parent.DeleteAsync($"/api/media/{photo}", Ct);
        await Sweep();

        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("media.in-use", await ErrorCode(blocked));
        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, photo));

        await s.Parent.DeleteAsync(SlotUrl(s), Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/media/{photo}", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_photo_nothing_uses_any_more_is_swept_but_one_a_running_game_has_survives()
    {
        var s = await WithToolSlot();
        var kept = await Upload(s.Parent);
        var dropped = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, kept);
        await s.StartSession(); // the game takes a copy of the plan with "kept" in it
        await SetPhoto(s.Parent, s, dropped);
        await SetPhoto(s.Parent, s, await Upload(s.Parent)); // "dropped" is replaced before anyone saw it

        await Sweep();

        Assert.Equal(HttpStatusCode.OK, await Status(s.Parent, kept)); // the running game needs it
        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, dropped));
    }

    [Fact]
    public async Task Syncing_after_the_plan_drops_a_slot_lets_its_photo_go()
    {
        var s = await WithToolSlot();
        var photo = await Upload(s.Parent);
        await SetPhoto(s.Parent, s, photo);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks", "[]")).StatusCode);

        var synced = await s.Parent.PostAsync($"/api/hunts/{s.HuntId}/entry-points", null, Ct);

        Assert.Equal(HttpStatusCode.OK, synced.StatusCode);
        Assert.Equal(0, (await Body(synced)).GetProperty("slots").GetArrayLength());
        await Sweep();
        Assert.Equal(HttpStatusCode.NotFound, await Status(s.Parent, photo));
    }
}

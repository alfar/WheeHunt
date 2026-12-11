using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Media.Domain.Assets;
using Media.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WheeHunts.Domain.Play;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>
/// The hunt-first model through the real API: one scan to play (the "new session" code and the join code), the to-do list
/// that gates the code, lifting scenes into a blueprint and adding one to a hunt, images in hunts and blueprints, and who may
/// do any of it.
/// </summary>
public class HuntFirstApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static async Task<string> ErrorCode(HttpResponseMessage r) => (await Json(r)).GetProperty("code").GetString()!;

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static async Task<Guid> Upload(HttpClient client, string visibility)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(MediaTestImages.Png(60, 40)), "file", "photo.png");
        form.Add(new StringContent(visibility), "visibility");
        var response = await client.PostAsync("/api/media", form, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private static string AssetImage(string id, Guid media) =>
        $$"""{ "id": "{{id}}", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{media}}" }, "alt": "Et billede" } }""";

    private const string EmptyImage =
        """{ "id": "pic", "type": "image", "config": { "image": { "kind": "none" }, "alt": "Et billede" } }""";

    private static string BoxBlocks(string extra) =>
        $$"""[ { "id": "box-text", "type": "text", "config": { "text": "En kasse" } }, {{extra}} ]""";

    private static string ViewSceneId(JsonElement view) => view.GetProperty("scene").GetProperty("id").GetString()!;

    // ---- One scan to play ----

    [Fact]
    public async Task Scanning_the_start_code_starts_a_game_and_lands_in_the_start_scene()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var client = factory.CreateClient();

        var response = await s.Scan(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.True(body.GetProperty("deviceToken").GetString()!.Length >= 43);
        var view = body.GetProperty("view");
        Assert.Equal(s.HallId.ToString(), ViewSceneId(view)); // the first scene made is the start scene
        Assert.Contains("gate", view.GetProperty("scene").GetProperty("blocks").EnumerateArray().Select(b => b.GetProperty("id").GetString()));
        Assert.Equal("Holdet", view.GetProperty("character").GetProperty("name").GetString());

        // The phone can play on at once, and the parent sees one running game with one phone and a code to share.
        var phone = new Phone(client, body.GetProperty("deviceToken").GetString()!);
        Assert.Equal(HttpStatusCode.OK, (await phone.Attempt("gate", PlayScenario.Answer)).StatusCode);
        var sessions = (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).EnumerateArray().ToList();
        var session = Assert.Single(sessions);
        Assert.Equal("Active", session.GetProperty("status").GetString());
        Assert.Equal(1, session.GetProperty("deviceCount").GetInt32());
        Assert.Matches("^[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{6}$", session.GetProperty("joinCode").GetString()!);
    }

    [Fact]
    public async Task Every_scan_of_the_start_code_makes_its_own_game()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var one = factory.CreateClient();
        using var two = factory.CreateClient();

        var first = await PlayScenario.PhoneFrom(one, await s.Scan(one));
        var second = await PlayScenario.PhoneFrom(two, await s.Scan(two));
        (await first.Attempt("gate", PlayScenario.Answer)).EnsureSuccessStatusCode();

        // The games do not share anything: the second still has its gate shut.
        Assert.DoesNotContain("secret", Phone.BlockIds(await second.CurrentView()));
        Assert.Contains("secret", Phone.BlockIds(await first.CurrentView()));
        Assert.Equal(2, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).GetArrayLength());
    }

    [Fact]
    public async Task A_second_phone_joins_the_running_game_with_its_code_and_lands_in_the_start_scene()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var first = factory.CreateClient();
        await PlayScenario.PhoneFrom(first, await s.Scan(first));
        var joinCode = (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct)))[0].GetProperty("joinCode").GetString()!;

        var friend = await s.JoinAsync(joinCode);

        Assert.Equal(s.HallId.ToString(), ViewSceneId(await friend.CurrentView()));
        Assert.Equal(2, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct)))[0].GetProperty("deviceCount").GetInt32());
    }

    [Fact]
    public async Task A_start_code_that_is_unknown_blank_too_long_or_replaced_starts_nothing()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var client = factory.CreateClient();
        var old = s.StartToken;

        foreach (var token in new[] { "", "   ", "no-such-code", new string('x', 500), s.Cards[s.HallId] }) // a scene card is not a start code
        {
            var response = await s.Scan(client, token);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("play.start.invalid", await ErrorCode(response));
        }

        // The author replaces the code (it leaked): the old one dies, the new one works, the scene cards are untouched.
        var cards = new Dictionary<Guid, string>(s.Cards);
        Assert.Equal(HttpStatusCode.OK, (await s.Parent.PostAsync($"/api/hunts/{s.HuntId}/start-token/regenerate", null, Ct)).StatusCode);
        await s.Refresh();

        Assert.NotEqual(old, s.StartToken);
        Assert.Equal("play.start.invalid", await ErrorCode(await s.Scan(client, old)));
        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
        Assert.Equal(cards, s.Cards);
        Assert.Equal(1, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).GetArrayLength()); // only the good scan
    }

    [Fact]
    public async Task A_joined_game_that_has_ended_cannot_be_joined_and_its_start_code_still_starts_a_new_one()
    {
        var s = await PlayScenario.CreateAsync(factory); // a running game with a join code
        Assert.Equal(HttpStatusCode.OK, (await s.Parent.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct)).StatusCode);
        using var client = factory.CreateClient();

        var join = await client.PostAsJsonAsync("/api/play/join", new { joinCode = s.JoinCode }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, join.StatusCode);
        Assert.Equal("play.join.invalid", await ErrorCode(join));

        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
    }

    [Fact]
    public async Task Several_roles_leave_the_phone_without_one_in_the_start_scene_until_it_picks()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true, startSession: false);
        using var client = factory.CreateClient();

        var response = await s.Scan(client);

        // The hunt has two roles to choose from but no picker in the start scene: that is a to-do, so the code is refused.
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("play.start.incomplete", await ErrorCode(response));

        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks", """
            [ { "id": "who", "type": "character-picker", "config": {} },
              { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND", "prompt": "Hvilket ord?" } } ]
            """)).StatusCode);

        var started = await s.Scan(client);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var body = await Json(started);
        var view = body.GetProperty("view");
        Assert.Equal(JsonValueKind.Null, view.GetProperty("character").ValueKind); // no role yet
        Assert.Equal(s.HallId.ToString(), ViewSceneId(view)); // but it sees the start scene, with the picker
        Assert.Contains("who", Phone.BlockIds(view));

        var phone = new Phone(client, body.GetProperty("deviceToken").GetString()!);
        (await phone.Choose("thief")).EnsureSuccessStatusCode();
        var chosen = await phone.CurrentView();
        Assert.Equal("thief", chosen.GetProperty("character").GetProperty("id").GetString());
        Assert.Equal(s.HallId.ToString(), ViewSceneId(chosen));
    }

    // ---- The to-do list gates the code ----

    [Fact]
    public async Task A_hunt_with_something_still_to_do_cannot_be_started_from_the_code_but_the_author_can_test_it()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks", BoxBlocks(EmptyImage))).StatusCode);
        using var client = factory.CreateClient();

        // The author sees what is left.
        var validation = await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/validation", Ct));
        var todo = Assert.Single(validation.GetProperty("issues").EnumerateArray(), i => i.GetProperty("code").GetString() == "hunt.field.missing");
        Assert.Equal("pic", todo.GetProperty("subject").GetString());
        Assert.Equal(s.BoxId.ToString(), todo.GetProperty("parameters").GetProperty("scene").GetString());
        Assert.Contains("image", todo.GetProperty("parameters").GetProperty("field").GetString());

        // A phone is refused, with the number of things to do, in the language of the request.
        var refused = await s.Scan(client);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await Json(refused);
        Assert.Equal("play.start.incomplete", problem.GetProperty("code").GetString());
        Assert.Equal(1, problem.GetProperty("parameters").GetProperty("count").GetInt32());
        Assert.Equal("Jagten er ikke færdig endnu: 1 ting mangler.", problem.GetProperty("detail").GetString());
        Assert.Equal(0, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).GetArrayLength());

        // The author's own test run (a session with a join code) is allowed while the hunt is unfinished.
        await s.StartSession();
        var phone = await s.JoinAsync();
        Assert.Equal(s.HallId.ToString(), ViewSceneId(await phone.CurrentView()));

        // Fill in the image and the code works.
        var image = await Upload(s.Parent, "private");
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks", BoxBlocks(AssetImage("pic", image)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
    }

    [Fact]
    public async Task A_blueprint_may_stay_unfinished_and_never_reports_what_is_missing()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var (blueprint, scene) = await s.NewBlueprintWithScene();

        var saved = await Put(s.Parent, $"/api/blueprints/{blueprint}/scenes/{scene}/blocks", $"[ {EmptyImage} ]");

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var validation = await Json(await s.Parent.GetAsync($"/api/blueprints/{blueprint}/validation", Ct));
        Assert.DoesNotContain(validation.GetProperty("issues").EnumerateArray(), i => i.GetProperty("code").GetString()!.StartsWith("hunt."));
    }

    // ---- The limit and the expiry ----

    [Fact]
    public async Task A_hunt_allows_only_so_many_games_started_from_the_code_at_once()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/settings", """{ "maxActiveSessions": 2 }""")).StatusCode);
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
        var refused = await s.Scan(client);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await Json(refused);
        Assert.Equal("play.start.limit", problem.GetProperty("code").GetString());
        Assert.Equal(2, problem.GetProperty("parameters").GetProperty("max").GetInt32());

        // Ending a game makes room for exactly one more.
        var running = (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).EnumerateArray().ToList();
        var toEnd = running.Last().GetProperty("id").GetGuid(); // the oldest
        Assert.Equal(HttpStatusCode.OK, (await s.Parent.PostAsync($"/api/sessions/{toEnd}/end", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Scan(client)).StatusCode);
        Assert.Equal("play.start.limit", await ErrorCode(await s.Scan(client)));

        // The author's own test run is never refused by the limit (it only counts toward it).
        Assert.Equal(HttpStatusCode.Created, (await s.Post($"/api/hunts/{s.HuntId}/sessions", new { })).StatusCode);
    }

    [Fact]
    public async Task The_limit_is_the_owners_to_set_and_stays_between_one_and_fifty()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var other = await factory.CreateAuthorClientAsync();

        foreach (var bad in new[] { 0, -1, 51 })
        {
            var response = await Put(s.Parent, $"/api/hunts/{s.HuntId}/settings", $$"""{ "maxActiveSessions": {{bad}} }""");
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("hunt.sessions.max", await ErrorCode(response));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await Put(other, $"/api/hunts/{s.HuntId}/settings", """{ "maxActiveSessions": 50 }""")).StatusCode);
        Assert.Equal(5, (await s.Refresh()).GetProperty("maxActiveSessions").GetInt32());
    }

    [Fact]
    public async Task A_game_nobody_touches_for_hours_ends_and_stops_counting_against_the_limit()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/settings", """{ "maxActiveSessions": 1 }""")).StatusCode);
        using var client = factory.CreateClient();
        var forgotten = await PlayScenario.PhoneFrom(client, await s.Scan(client));
        Assert.Equal("play.start.limit", await ErrorCode(await s.Scan(factory.CreateClient())));

        using (factory.Clock.Advance(TimeSpan.FromHours(13)))
        {
            // The forgotten game does not hold the place any more, even before the sweep has run.
            using var second = factory.CreateClient();
            var fresh = await PlayScenario.PhoneFrom(second, await s.Scan(second));

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>();
            var ended = await IdleSessionSweeper.EndIdleAsync(db, factory.Clock.GetUtcNow(), TimeSpan.FromHours(12), Ct);

            Assert.True(ended >= 1); // every other idle game in this database ends too
            Assert.Equal("Ended", (await forgotten.CurrentView()).GetProperty("status").GetString()); // looking is still allowed
            Assert.Equal("Active", (await fresh.CurrentView()).GetProperty("status").GetString()); // the new game is not idle
            Assert.Equal(HttpStatusCode.Conflict, (await forgotten.Attempt("gate", PlayScenario.Answer)).StatusCode);
        }
    }

    [Fact]
    public async Task A_game_that_is_being_played_is_not_ended_by_the_sweep()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var client = factory.CreateClient();
        var phone = await PlayScenario.PhoneFrom(client, await s.Scan(client));

        using (factory.Clock.Advance(TimeSpan.FromHours(11)))
        {
            (await phone.Attempt("gate", "wrong")).EnsureSuccessStatusCode(); // a wrong answer is somebody playing
        }

        using (factory.Clock.Advance(TimeSpan.FromHours(13)))
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>();
            // The last move was at +11 hours and it is +13 now: two idle hours, not twelve. Without the move it would end.
            await IdleSessionSweeper.EndIdleAsync(db, factory.Clock.GetUtcNow(), TimeSpan.FromHours(12), Ct);
        }

        Assert.Equal("Active", (await phone.CurrentView()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Starting_from_the_code_is_rate_limited_per_client()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Play:JoinPermitsPerMinute", "2"));
        using var client = limited.CreateClient();

        async Task<HttpStatusCode> Scan(string token) =>
            (await client.PostAsJsonAsync("/api/play/start", new { token }, Ct)).StatusCode;

        Assert.Equal(HttpStatusCode.NotFound, await Scan("AAAAAAAAAAAAAAAAAAAAAA"));
        Assert.Equal(HttpStatusCode.NotFound, await Scan("AAAAAAAAAAAAAAAAAAAAAB"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await Scan("AAAAAAAAAAAAAAAAAAAAAC"));
    }

    [Fact]
    public async Task A_phone_can_ask_whether_a_start_code_is_for_the_hunt_it_is_playing()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        var other = await PlayScenario.CreateAsync(factory);

        async Task<bool> SameHunt(Phone p, string token)
        {
            var response = await p.Client.PostAsJsonAsync("/api/play/start/match", new { token }, Ct);
            response.EnsureSuccessStatusCode();
            return (await Json(response)).GetProperty("sameHunt").GetBoolean();
        }

        Assert.True(await SameHunt(phone, s.StartToken));
        Assert.False(await SameHunt(phone, other.StartToken)); // another hunt's code
        Assert.False(await SameHunt(phone, "AAAAAAAAAAAAAAAAAAAAAA")); // unknown: same answer, nothing to learn
        Assert.False(await SameHunt(phone, ""));

        // It only asks: no game was started.
        Assert.Equal(1, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).GetArrayLength());
    }

    [Fact]
    public async Task Asking_whether_a_start_code_matches_needs_a_phone_that_is_in_a_game()
    {
        var s = await PlayScenario.CreateAsync(factory);
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/play/start/match", new { token = s.StartToken }, Ct)).StatusCode);

        using var unknown = factory.CreateClient();
        unknown.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Device", new string('x', 40));
        Assert.Equal(HttpStatusCode.Unauthorized, (await unknown.PostAsJsonAsync("/api/play/start/match", new { token = s.StartToken }, Ct)).StatusCode);
    }

    // ---- Lifting and adding ----

    [Fact]
    public async Task Lifting_scenes_makes_a_blueprint_with_what_they_need_and_reports_what_it_left_out()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Hallen", sceneIds = new[] { s.HallId } });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        var blueprint = body.GetProperty("blueprint");
        Assert.Equal("blueprint", blueprint.GetProperty("kind").GetString());
        Assert.Equal("Hallen", blueprint.GetProperty("title").GetString());
        Assert.Equal(["Hallen"], blueprint.GetProperty("scenes").EnumerateArray().Select(x => x.GetProperty("title").GetString()));
        Assert.Equal(1, blueprint.GetProperty("scenes")[0].GetProperty("blocks").EnumerateArray().Count(b => b.GetProperty("id").GetString() == "gate"));
        Assert.Equal(JsonValueKind.Null, blueprint.GetProperty("startToken").ValueKind);

        // The rule about the box points outside the selection, so it was left out, and the author is told.
        var left = body.GetProperty("leftOut").EnumerateArray().Single(l => l.GetProperty("id").GetString() == "enter-box");
        Assert.Equal(("rule", "outside"), (left.GetProperty("kind").GetString(), left.GetProperty("reason").GetString()));
        var rules = blueprint.GetProperty("rules").GetProperty("interactions").EnumerateArray().Select(i => i.GetProperty("id").GetString()).ToList();
        Assert.Contains("solve", rules);
        Assert.DoesNotContain("enter-box", rules);

        // It is the author's, listed with their blueprints, and the hunt is untouched.
        Assert.Contains((await Json(await s.Parent.GetAsync("/api/blueprints", Ct))).EnumerateArray(), b => b.GetProperty("id").GetGuid() == blueprint.GetProperty("id").GetGuid());
        Assert.Equal(2, (await s.Refresh()).GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task A_private_photo_never_goes_into_a_blueprint_but_a_public_image_does()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var photo = await Upload(s.Parent, "private");
        var icon = await Upload(s.Parent, "public");
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks",
            $"[ {AssetImage("photo", photo)}, {AssetImage("icon", icon)} ]")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/items",
            $$"""[ { "id": "nøgle", "name": "Nøglen", "icon": { "kind": "asset", "mediaId": "{{photo}}" } } ]""")).StatusCode);

        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Kassen", sceneIds = new[] { s.BoxId } }));

        var blueprint = lifted.GetProperty("blueprint");
        var text = blueprint.GetRawText();
        Assert.DoesNotContain(photo.ToString(), text);
        Assert.Contains(icon.ToString(), text);
        var blocks = blueprint.GetProperty("scenes")[0].GetProperty("blocks").EnumerateArray().ToDictionary(b => b.GetProperty("id").GetString()!);
        Assert.Equal("none", blocks["photo"].GetProperty("config").GetProperty("image").GetProperty("kind").GetString()); // an empty image: still to do
        Assert.Equal(icon.ToString(), blocks["icon"].GetProperty("config").GetProperty("image").GetProperty("mediaId").GetString());

        // And the stored blueprint is that: reading it again shows the same.
        var again = await Json(await s.Parent.GetAsync($"/api/blueprints/{blueprint.GetProperty("id").GetGuid()}", Ct));
        Assert.DoesNotContain(photo.ToString(), again.GetRawText());
    }

    [Fact]
    public async Task Lifting_nothing_or_a_scene_that_is_not_in_the_hunt_is_refused()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var none = await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Tom", sceneIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        Assert.Equal("lift.empty", await ErrorCode(none));

        var strange = await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Fremmed", sceneIds = new[] { Guid.NewGuid() } });
        Assert.Equal("scene.not-found", await ErrorCode(strange));

        Assert.Equal(HttpStatusCode.BadRequest, (await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "", sceneIds = new[] { s.HallId } })).StatusCode);
        Assert.Equal(0, (await Json(await s.Parent.GetAsync("/api/blueprints", Ct))).GetArrayLength());
    }

    [Fact]
    public async Task A_blueprint_can_be_added_to_a_hunt_twice_and_each_copy_plays_on_its_own()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Begge", sceneIds = new[] { s.HallId, s.BoxId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();
        var target = await Json(await s.Post("/api/hunts", new { title = "Ny jagt" }));
        var targetId = target.GetProperty("id").GetGuid();

        var first = await Json(await s.Post($"/api/hunts/{targetId}/blueprints", new { blueprintId }));
        var second = await Json(await s.Post($"/api/hunts/{targetId}/blueprints", new { blueprintId }));

        var hunt = second.GetProperty("hunt");
        var scenes = hunt.GetProperty("scenes").EnumerateArray().ToList();
        Assert.Equal(4, scenes.Count);
        Assert.Equal(4, scenes.Select(x => x.GetProperty("id").GetGuid()).Distinct().Count());
        Assert.Equal(4, hunt.GetProperty("entryPoints").GetArrayLength()); // a card for each, at once

        // Block ids are unique across the hunt: the second copy got suffixes, in its rules as well.
        var blockIds = scenes.SelectMany(x => x.GetProperty("blocks").EnumerateArray()).Select(b => b.GetProperty("id").GetString()).ToList();
        Assert.Equal(blockIds.Count, blockIds.Distinct().Count());
        Assert.Contains("gate", blockIds);
        Assert.Contains("gate-2", blockIds);
        var interactions = hunt.GetProperty("rules").GetProperty("interactions").EnumerateArray().ToList();
        Assert.Equal(interactions.Count, interactions.Select(i => i.GetProperty("id").GetString()).Distinct().Count());
        Assert.Contains(interactions, i => i.GetProperty("on").TryGetProperty("puzzle", out var p) && p.GetString() == "gate-2");

        // The answer says where each scene went, and the start scene is the first one added.
        Assert.Equal(2, first.GetProperty("scenes").EnumerateObject().Count());
        var firstCopies = first.GetProperty("scenes").EnumerateObject().Select(p => p.Value.GetGuid()).ToList();
        Assert.Contains(hunt.GetProperty("startSceneId").GetGuid(), firstCopies); // the start scene is from the first add, not the second
        Assert.All(first.GetProperty("scenes").EnumerateObject(), p => Assert.Contains(scenes, x => x.GetProperty("id").GetString() == p.Value.GetString()));

        // The copies are unconnected, and a game on the new hunt plays.
        Assert.Equal(0, hunt.GetProperty("connections").GetArrayLength());
        var started = await s.Post($"/api/hunts/{targetId}/sessions", new { });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
    }

    [Fact]
    public async Task A_rejected_add_leaves_the_hunt_as_it_was()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var empty = await Json(await s.Post("/api/blueprints", new { title = "Tom" }));
        var before = (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct))).GetRawText();

        var response = await s.Post($"/api/hunts/{s.HuntId}/blueprints", new { blueprintId = empty.GetProperty("id").GetGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("fragment.empty", await ErrorCode(response));
        Assert.Equal(before, (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct))).GetRawText());
    }

    [Fact]
    public async Task A_blueprint_marks_an_entry_and_exit_scene_and_the_add_hands_back_their_copies()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Begge", sceneIds = new[] { s.HallId, s.BoxId } }));
        var blueprint = lifted.GetProperty("blueprint");
        var blueprintId = blueprint.GetProperty("id").GetGuid();
        var scenes = blueprint.GetProperty("scenes").EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).ToList();

        var marked = await Put(s.Parent, $"/api/blueprints/{blueprintId}/entry-exit", $$"""{ "entrySceneId": "{{scenes[0]}}", "exitSceneId": "{{scenes[1]}}" }""");
        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);
        var wrong = await Put(s.Parent, $"/api/blueprints/{blueprintId}/entry-exit", $$"""{ "entrySceneId": "{{Guid.NewGuid()}}" }""");
        Assert.Equal("scene.not-found", await ErrorCode(wrong));

        var added = await Json(await s.Post($"/api/hunts/{s.HuntId}/blueprints", new { blueprintId }));

        var map = added.GetProperty("scenes");
        Assert.Equal(map.GetProperty(scenes[0].ToString()).GetGuid(), added.GetProperty("entrySceneId").GetGuid());
        Assert.Equal(map.GetProperty(scenes[1].ToString()).GetGuid(), added.GetProperty("exitSceneId").GetGuid());
    }

    [Fact]
    public async Task A_hunt_can_start_from_a_copy_of_a_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Begge", sceneIds = new[] { s.HallId, s.BoxId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();

        var created = await s.Post("/api/hunts", new { title = "Mormors jagt", blueprintId });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var hunt = await Json(created);
        Assert.Equal("hunt", hunt.GetProperty("kind").GetString());
        Assert.Equal(2, hunt.GetProperty("scenes").GetArrayLength());
        Assert.Equal(2, hunt.GetProperty("entryPoints").GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, hunt.GetProperty("startSceneId").ValueKind);
        // Changing the copy never changes the blueprint.
        var copyScene = hunt.GetProperty("scenes")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{hunt.GetProperty("id").GetGuid()}/scenes/{copyScene}/blocks", "[]")).StatusCode);
        var blueprint = await Json(await s.Parent.GetAsync($"/api/blueprints/{blueprintId}", Ct));
        Assert.All(blueprint.GetProperty("scenes").EnumerateArray(), x => Assert.NotEqual(0, x.GetProperty("blocks").GetArrayLength()));
    }

    // ---- Who may do what ----

    [Fact]
    public async Task Another_author_cannot_read_validate_lift_add_to_or_start_my_hunt_or_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Min", sceneIds = new[] { s.HallId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();
        using var thief = await factory.CreateAuthorClientAsync("Tyv");
        var mine = await Json(await thief.PostAsJsonAsync("/api/hunts", new { title = "Tyvens" }, Ct));
        var theirs = mine.GetProperty("id").GetGuid();

        var attempts = new List<(string What, HttpResponseMessage Response)>
        {
            ("read hunt", await thief.GetAsync($"/api/hunts/{s.HuntId}", Ct)),
            ("validate hunt", await thief.GetAsync($"/api/hunts/{s.HuntId}/validation", Ct)),
            ("lift hunt", await thief.PostAsJsonAsync($"/api/hunts/{s.HuntId}/lift", new { title = "Stjålet", sceneIds = new[] { s.HallId } }, Ct)),
            ("add to hunt", await thief.PostAsJsonAsync($"/api/hunts/{s.HuntId}/blueprints", new { blueprintId = theirs }, Ct)),
            ("start-edit hunt", await thief.PostAsync($"/api/hunts/{s.HuntId}/start-token/regenerate", null, Ct)),
            ("settings", await Put(thief, $"/api/hunts/{s.HuntId}/settings", """{ "maxActiveSessions": 1 }""")),
            ("test run", await thief.PostAsJsonAsync($"/api/hunts/{s.HuntId}/sessions", new { }, Ct)),
            ("read blueprint", await thief.GetAsync($"/api/blueprints/{blueprintId}", Ct)),
            ("validate blueprint", await thief.GetAsync($"/api/blueprints/{blueprintId}/validation", Ct)),
            ("edit blueprint", await Put(thief, $"/api/blueprints/{blueprintId}/entry-exit", "{}")),
            ("delete blueprint", await thief.DeleteAsync($"/api/blueprints/{blueprintId}", Ct)),
            ("add their blueprint to my hunt", await thief.PostAsJsonAsync($"/api/hunts/{theirs}/blueprints", new { blueprintId }, Ct)),
            ("start a hunt from my blueprint", await thief.PostAsJsonAsync("/api/hunts", new { title = "Kopi", blueprintId }, Ct)),
        };

        foreach (var (what, response) in attempts)
        {
            Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{what}: expected 404, got {(int)response.StatusCode}.");
        }

        // Nothing leaked and nothing was made, and the owner still has all of it.
        Assert.Equal(0, (await Json(await thief.GetAsync("/api/blueprints", Ct))).GetArrayLength());
        Assert.Equal([theirs], (await Json(await thief.GetAsync("/api/hunts", Ct))).EnumerateArray().Select(h => h.GetProperty("id").GetGuid()));
        Assert.Equal(0, (await Json(await thief.GetAsync($"/api/hunts/{theirs}", Ct))).GetProperty("scenes").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await s.Parent.GetAsync($"/api/blueprints/{blueprintId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task The_new_endpoints_need_a_signed_in_author_except_the_two_codes_a_phone_uses()
    {
        using var anonymous = factory.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/hunts/{id}/lift", new { title = "x", sceneIds = new[] { id } }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/hunts/{id}/blueprints", new { blueprintId = id }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/hunts/{id}/start-token/regenerate", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/hunts/{id}/validation", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/blueprints/{id}/validation", Ct)).StatusCode);

        // The phone's way in needs no login, and says "no" in the same way for every bad code.
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostAsJsonAsync("/api/play/start", new { token = "nope" }, Ct)).StatusCode);
    }

    // ---- Images in hunts and blueprints ----

    [Fact]
    public async Task A_hunt_may_use_its_authors_private_photo_but_not_someone_elses()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var stranger = await factory.CreateAuthorClientAsync("Fremmed");
        var mine = await Upload(s.Parent, "private");
        var theirs = await Upload(stranger, "private");
        var shared = await Upload(stranger, "public");
        var url = $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks";

        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, url, $"[ {AssetImage("a", mine)} ]")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, url, $"[ {AssetImage("a", shared)} ]")).StatusCode); // public: anyone's

        // Someone else's private photo is refused exactly like one that does not exist, so ids cannot be probed.
        var foreign = await Put(s.Parent, url, $"[ {AssetImage("a", theirs)} ]");
        var missing = await Put(s.Parent, url, $"[ {AssetImage("a", Guid.NewGuid())} ]");
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("blueprint.media.unavailable", await ErrorCode(foreign));
        Assert.Equal("blueprint.media.unavailable", await ErrorCode(missing));

        // The same rule applies to item icons and to setup blocks in a hunt.
        var icon = await Put(s.Parent, $"/api/hunts/{s.HuntId}/items", $$"""[ { "id": "a", "name": "A", "icon": { "kind": "asset", "mediaId": "{{theirs}}" } } ]""");
        Assert.Equal("blueprint.media.unavailable", await ErrorCode(icon));
        var setup = await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/setup-blocks",
            $$"""[ { "id": "step", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{theirs}}" }, "alt": "x" } } ]""");
        Assert.Equal("blueprint.media.unavailable", await ErrorCode(setup));
    }

    [Fact]
    public async Task A_private_photo_in_a_hunt_reaches_a_phone_only_as_a_signed_address()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var photo = await Upload(s.Parent, "private");
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks", $$"""
            [ {{AssetImage("picture", photo)}} ]
            """)).StatusCode);
        using var client = factory.CreateClient();

        var response = await s.Scan(client);

        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("mediaId", body); // the phone never sees an asset id
        var image = JsonDocument.Parse(body).RootElement.GetProperty("view").GetProperty("scene").GetProperty("blocks")[0]
            .GetProperty("content").GetProperty("image");
        Assert.False(image.TryGetProperty("mediaId", out _));
        var url = image.GetProperty("url").GetString()!;
        Assert.StartsWith($"/api/media/{photo}/display?exp=", url);
        Assert.Contains("&sig=", url);

        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync(url, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync($"/api/media/{photo}/display", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync(url.Replace("&sig=", "&sig=00"), Ct)).StatusCode);
    }

    // ---- What keeps an upload alive ----

    [Fact]
    public async Task Media_keeps_every_image_a_hunt_a_blueprint_or_a_running_game_still_uses_and_sweeps_the_rest()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var inBlock = await Upload(s.Parent, "private");
        var inIcon = await Upload(s.Parent, "private");
        var inSetup = await Upload(s.Parent, "private");
        var onlyInGame = await Upload(s.Parent, "private");
        var inBlueprint = await Upload(s.Parent, "public");
        var unused = await Upload(s.Parent, "private");
        var hunt = $"/api/hunts/{s.HuntId}";

        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"{hunt}/scenes/{s.BoxId}/blocks", $"[ {AssetImage("a", inBlock)} ]")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"{hunt}/items", $$"""[ { "id": "k", "name": "K", "icon": { "kind": "asset", "mediaId": "{{inIcon}}" } } ]""")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"{hunt}/scenes/{s.BoxId}/setup-blocks",
            $$"""[ { "id": "step", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{inSetup}}" }, "alt": "x" } } ]""")).StatusCode);
        var (blueprint, scene) = await s.NewBlueprintWithScene();
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"/api/blueprints/{blueprint}/scenes/{scene}/blocks", $"[ {AssetImage("b", inBlueprint)} ]")).StatusCode);

        // A game that started while the photo was in the hunt keeps it even after the author takes it out.
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"{hunt}/scenes/{s.HallId}/blocks", $"[ {AssetImage("g", onlyInGame)} ]")).StatusCode);
        await s.StartSession();
        Assert.Equal(HttpStatusCode.OK, (await Put(s.Parent, $"{hunt}/scenes/{s.HallId}/blocks", "[]")).StatusCode);

        using var scope = factory.Services.CreateScope();
        var references = scope.ServiceProvider.GetRequiredService<IMediaReferences>();
        var all = new[] { inBlock, inIcon, inSetup, onlyInGame, inBlueprint, unused };

        var used = await references.FindReferencedAsync(all, Ct);

        Assert.Equal(new[] { inBlock, inIcon, inSetup, onlyInGame, inBlueprint }.Order(), used.Order());
        Assert.DoesNotContain(unused, used);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>What a parent does: author the content, make a Hunt, print the cards, start and end games.</summary>
public class HuntApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static async Task<HttpResponseMessage> PutRaw(HttpClient client, string url, string json, string? language = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        if (language is not null) request.Headers.Add("Accept-Language", language);
        return await client.SendAsync(request, Ct);
    }

    // --- Authoring the content ---

    [Fact]
    public async Task Blocks_characters_and_rules_are_stored_and_returned_with_the_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true, startSession: false);

        var blueprint = await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));

        var hall = blueprint.GetProperty("scenes").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.HallId);
        Assert.Equal(["intro", "gate", "secret"], hall.GetProperty("blocks").EnumerateArray().Select(b => b.GetProperty("id").GetString()));
        Assert.Equal(["thief", "priest"], blueprint.GetProperty("characters").EnumerateArray().Select(c => c.GetProperty("id").GetString()));
        Assert.Equal(3, blueprint.GetProperty("rules").GetProperty("interactions").GetArrayLength());
    }

    [Fact]
    public async Task A_new_blueprint_has_no_blocks_characters_or_rules()
    {
        using var parent = await factory.CreateAuthorClientAsync();

        var created = await Json(await parent.PostAsJsonAsync("/api/blueprints", new { title = "Tom" }, Ct));

        Assert.Equal(0, created.GetProperty("characters").GetArrayLength());
        Assert.Equal(JsonValueKind.Object, created.GetProperty("rules").ValueKind);
    }

    [Fact]
    public async Task Invalid_blocks_are_rejected_with_the_path_in_danish_by_default()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutRaw(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks",
            """[ { "id": "a", "type": "hologram", "config": {} } ]""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("rules.unknown-type", problem.GetProperty("code").GetString());
        Assert.Equal("$[0].type", problem.GetProperty("parameters").GetProperty("path").GetString());
        Assert.Equal("Ukendt type ved $[0].type.", problem.GetProperty("detail").GetString());
        Assert.Contains("hologram", problem.GetProperty("message").GetString()); // the English technical message
    }

    [Fact]
    public async Task Invalid_content_errors_follow_the_accept_language_header()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutRaw(s.Parent, $"/api/hunts/{s.HuntId}/rules",
            """{ "interactions": [ { "id": "x", "on": { "type": "sneeze" } } ] }""", language: "en");

        var problem = await Json(response);
        Assert.Equal("rules.unknown-type", problem.GetProperty("code").GetString());
        Assert.Equal("Unknown type at $.interactions[0].on.type.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_rejected_document_leaves_the_stored_content_untouched()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        await PutRaw(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks", """[ { "id": "x", "type": "nope", "config": {} } ]""");

        var blueprint = await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));
        var hall = blueprint.GetProperty("scenes").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == s.HallId);
        Assert.Equal(3, hall.GetProperty("blocks").GetArrayLength());
    }

    [Fact]
    public async Task Malformed_json_is_a_client_error_not_a_crash()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutRaw(s.Parent, $"/api/hunts/{s.HuntId}/rules", "{ not json");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("request.invalid", problem.GetProperty("code").GetString());
        Assert.Equal("Forespørgslen kunne ikke læses.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("JsonElement", problem.ToString()); // no framework internals in the answer
    }

    [Fact]
    public async Task Block_ids_must_be_unique_across_scenes()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await PutRaw(s.Parent, $"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks",
            """[ { "id": "gate", "type": "text", "config": { "text": "x" } } ]""");

        Assert.Equal("rules.duplicate-id", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Another_author_cannot_edit_the_content()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        using var other = await factory.CreateAuthorClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await PutRaw(other, $"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks", "[]")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutRaw(other, $"/api/hunts/{s.HuntId}/characters", "[]")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutRaw(other, $"/api/hunts/{s.HuntId}/rules", "{}")).StatusCode);
    }

    // --- Hunts ---

    [Fact]
    public async Task A_hunt_has_a_card_for_every_scene_with_its_title_and_an_unguessable_token()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var hunt = await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));

        Assert.Equal("Julejagt", hunt.GetProperty("title").GetString());
        var entries = hunt.GetProperty("entryPoints").EnumerateArray().ToList();
        Assert.Equal(["Hallen", "Kassen"], entries.Select(e => e.GetProperty("sceneTitle").GetString()));
        Assert.All(entries, e => Assert.Matches("^[A-Za-z0-9_-]{22}$", e.GetProperty("token").GetString()!));
        Assert.Equal(2, entries.Select(e => e.GetProperty("token").GetString()).Distinct().Count());
    }

    [Fact]
    public async Task A_new_hunt_is_blank_and_has_its_own_start_token_and_limit()
    {
        using var parent = await factory.CreateAuthorClientAsync();

        var created = await parent.PostAsJsonAsync("/api/hunts", new { title = "Hos mormor", language = "da" }, Ct);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var hunt = await Json(created);
        Assert.Equal("hunt", hunt.GetProperty("kind").GetString());
        Assert.Equal("Hos mormor", hunt.GetProperty("title").GetString());
        Assert.Equal(0, hunt.GetProperty("scenes").GetArrayLength());
        Assert.Matches("^[A-Za-z0-9_-]{22}$", hunt.GetProperty("startToken").GetString()!);
        Assert.Equal(5, hunt.GetProperty("maxActiveSessions").GetInt32());
    }

    [Fact]
    public async Task A_hunt_cannot_be_made_from_an_empty_blueprint()
    {
        using var parent = await factory.CreateAuthorClientAsync();
        var blueprint = await Json(await parent.PostAsJsonAsync("/api/blueprints", new { title = "Tom" }, Ct));

        var response = await parent.PostAsJsonAsync(
            "/api/hunts", new { title = "Jagt", blueprintId = blueprint.GetProperty("id").GetGuid() }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("fragment.empty", problem.GetProperty("code").GetString());
        Assert.Equal("Der er ikke noget at tilføje: den har ingen scener.", problem.GetProperty("detail").GetString());
        Assert.Equal(0, (await Json(await parent.GetAsync("/api/hunts", Ct))).GetArrayLength()); // nothing was created
    }

    [Fact]
    public async Task A_hunt_cannot_be_made_from_someone_elses_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Min", sceneIds = new[] { s.HallId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();
        using var other = await factory.CreateAuthorClientAsync();

        var response = await other.PostAsJsonAsync("/api/hunts", new { title = "Stjålet", blueprintId }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("blueprint.not-found", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(0, (await Json(await other.GetAsync("/api/hunts", Ct))).GetArrayLength());
    }

    [Fact]
    public async Task Hunts_are_private_to_their_owner()
    {
        var s = await PlayScenario.CreateAsync(factory);
        using var other = await factory.CreateAuthorClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/hunts/{s.HuntId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/hunts/{s.HuntId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/hunts/{s.HuntId}/entry-points", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/hunts/{s.HuntId}/sessions", new { }, Ct)).StatusCode);
        Assert.Equal(0, (await Json(await other.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).GetArrayLength());
        Assert.Equal(0, (await Json(await other.GetAsync("/api/hunts", Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/sessions/{s.SessionId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task The_hunt_endpoints_need_a_signed_in_author()
    {
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/hunts", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/hunts/{Guid.NewGuid()}/sessions", new { }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/sessions/{Guid.NewGuid()}", Ct)).StatusCode);
    }

    [Fact]
    public async Task A_new_scene_gets_its_card_at_once_and_syncing_never_changes_existing_tokens()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var before = new Dictionary<Guid, string>(s.Cards);
        var attic = await s.AddScene("Loftet");

        var hunt = await s.Refresh();
        Assert.Equal(3, s.Cards.Count);
        Assert.True(s.Cards.ContainsKey(attic));

        // The explicit sync only repairs, so it changes nothing here.
        s.ReadCards(await Json(await s.Parent.PostAsync($"/api/hunts/{s.HuntId}/entry-points", null, Ct)));

        Assert.Equal(3, s.Cards.Count);
        Assert.Equal(before[s.HallId], s.Cards[s.HallId]);
        Assert.Equal(before[s.BoxId], s.Cards[s.BoxId]);
        Assert.Equal(hunt.GetProperty("entryPoints").GetArrayLength(), s.Cards.Count);
    }

    [Fact]
    public async Task Hunts_are_listed_with_their_scene_card_and_running_game_counts()
    {
        var s = await PlayScenario.CreateAsync(factory); // one game running

        var list = await Json(await s.Parent.GetAsync("/api/hunts", Ct));

        var item = list.EnumerateArray().Single(h => h.GetProperty("id").GetGuid() == s.HuntId);
        Assert.Equal(2, item.GetProperty("sceneCount").GetInt32());
        Assert.Equal(2, item.GetProperty("entryPointCount").GetInt32());
        Assert.Equal(1, item.GetProperty("activeSessionCount").GetInt32());
    }

    [Fact]
    public async Task Deleting_a_blueprint_never_touches_the_hunts_made_from_it()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Del", sceneIds = new[] { s.HallId, s.BoxId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();
        var copy = await Json(await s.Post("/api/hunts", new { title = "Kopi", blueprintId }));
        var copyId = copy.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/blueprints/{blueprintId}", Ct)).StatusCode);

        var after = await Json(await s.Parent.GetAsync($"/api/hunts/{copyId}", Ct));
        Assert.Equal(2, after.GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task A_hunt_and_a_blueprint_do_not_answer_to_each_others_addresses()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var lifted = await Json(await s.Post($"/api/hunts/{s.HuntId}/lift", new { title = "Del", sceneIds = new[] { s.HallId } }));
        var blueprintId = lifted.GetProperty("blueprint").GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await s.Parent.GetAsync($"/api/blueprints/{s.HuntId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Parent.GetAsync($"/api/hunts/{blueprintId}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Parent.PostAsync($"/api/hunts/{blueprintId}/sessions", null, Ct)).StatusCode);
        Assert.Equal(0, (await Json(await s.Parent.GetAsync("/api/hunts", Ct))).EnumerateArray().Count(h => h.GetProperty("id").GetGuid() == blueprintId));
    }

    [Fact]
    public async Task Deleting_a_scene_retires_its_card()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        var boxCard = s.BoxCard;

        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/hunts/{s.HuntId}/scenes/{s.BoxId}", Ct)).StatusCode);

        var response = await phone.Open(boxCard);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("play.entry.unknown", (await Json(response)).GetProperty("code").GetString());
    }

    // --- Sessions (the parent's side) ---

    [Fact]
    public async Task Starting_a_session_gives_a_short_join_code()
    {
        var s = await PlayScenario.CreateAsync(factory);

        var session = await Json(await s.Parent.GetAsync($"/api/sessions/{s.SessionId}", Ct));

        Assert.Matches("^[ABCDEFGHJKMNPQRSTUVWXYZ2-9]{6}$", s.JoinCode);
        Assert.Equal("Active", session.GetProperty("status").GetString());
        Assert.Equal(0, session.GetProperty("deviceCount").GetInt32());
    }

    [Fact]
    public async Task Sessions_are_listed_newest_first_and_count_phones()
    {
        var s = await PlayScenario.CreateAsync(factory);
        await s.JoinAsync();
        await s.JoinAsync();
        var first = s.SessionId;
        await s.StartSession(); // a second play-through of the same hunt, with a new code

        var list = (await Json(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/sessions", Ct))).EnumerateArray().ToList();

        Assert.Equal([s.SessionId, first], list.Select(x => x.GetProperty("id").GetGuid()));
        Assert.Equal([0, 2], list.Select(x => x.GetProperty("deviceCount").GetInt32()));
        Assert.NotEqual(list[0].GetProperty("joinCode").GetString(), list[1].GetProperty("joinCode").GetString());
    }

    [Fact]
    public async Task Ending_a_session_marks_it_ended_and_it_cannot_be_ended_twice()
    {
        var s = await PlayScenario.CreateAsync(factory);

        var ended = await s.Parent.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct);

        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        var body = await Json(ended);
        Assert.Equal("Ended", body.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("endedAt").ValueKind);

        var again = await s.Parent.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("play.session.ended", (await Json(again)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Deleting_a_hunt_removes_its_games_and_their_phones()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        Assert.Equal(HttpStatusCode.OK, (await phone.View()).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/hunts/{s.HuntId}", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.View()).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.Parent.GetAsync($"/api/sessions/{s.SessionId}", Ct)).StatusCode);
    }
}

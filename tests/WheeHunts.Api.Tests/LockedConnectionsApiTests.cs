using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// Locked connections through the real API: what an author may save, what the validator says, and that a phone cannot
/// open a locked or unreachable scene by scanning its card, without being told the rule.
/// </summary>
public class LockedConnectionsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // The fixture's rules set hunt/open when the code word "gate" in the hall is solved.
    private const string WhenOpen = """{ "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true }""";

    private static Task<HttpResponseMessage> Post(HttpClient client, string url, string json) =>
        client.PostAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static Task<HttpResponseMessage> Put(HttpClient client, string url, string json) =>
        client.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), Ct);

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private static Task<HttpResponseMessage> Connect(PlayScenario s, Guid from, Guid to, bool enforced, string? unlockWhen = null) =>
        Post(s.Parent, $"/api/hunts/{s.HuntId}/connections",
            $$"""{ "fromSceneId": "{{from}}", "toSceneId": "{{to}}", "enforced": {{(enforced ? "true" : "false")}}{{(unlockWhen is null ? "" : $", \"unlockWhen\": {unlockWhen}")}} }""");

    private static async Task<string> ErrorCode(HttpResponseMessage response) =>
        (await Body(response)).GetProperty("code").GetString()!;

    // --- saving ---

    [Fact]
    public async Task A_connection_with_an_unlock_condition_is_saved_and_comes_back_with_the_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await Connect(s, s.HallId, s.BoxId, enforced: true, WhenOpen);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("state", (await Body(response)).GetProperty("unlockWhen").GetProperty("type").GetString());
        var read = await Body(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));
        Assert.Equal("state", read.GetProperty("connections")[0].GetProperty("unlockWhen").GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_connection_without_a_condition_has_a_null_condition()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var created = await Body(await Connect(s, s.HallId, s.BoxId, enforced: false));

        Assert.Equal(JsonValueKind.Null, created.GetProperty("unlockWhen").ValueKind);
    }

    [Fact]
    public async Task A_condition_on_a_connection_that_is_not_enforced_is_refused_and_nothing_is_saved()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await Connect(s, s.HallId, s.BoxId, enforced: false, WhenOpen);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("connection.unlock.not-enforced", await ErrorCode(response));
        var read = await Body(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));
        Assert.Equal(0, read.GetProperty("connections").GetArrayLength());
    }

    [Fact]
    public async Task An_invalid_condition_is_refused_with_the_path_of_the_mistake()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await Connect(s, s.HallId, s.BoxId, enforced: true, """{ "type": "weather" }""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await Body(response);
        Assert.Equal("rules.unknown-type", body.GetProperty("code").GetString());
        Assert.Equal("$.unlockWhen.type", body.GetProperty("parameters").GetProperty("path").GetString());
    }

    [Fact]
    public async Task A_connection_is_updated_with_both_settings_at_once_and_a_request_without_a_condition_removes_it()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var id = (await Body(await Connect(s, s.HallId, s.BoxId, enforced: true, WhenOpen))).GetProperty("id").GetGuid();
        var url = $"/api/hunts/{s.HuntId}/connections/{id}";

        var changed = await Put(s.Parent, url, $$"""{ "enforced": true, "unlockWhen": {{WhenOpen.Replace("true", "false")}} }""");
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.False((await Body(changed)).GetProperty("unlockWhen").GetProperty("value").GetBoolean());

        var removed = await Put(s.Parent, url, """{ "enforced": true }""");
        Assert.Equal(JsonValueKind.Null, (await Body(removed)).GetProperty("unlockWhen").ValueKind);

        var refused = await Put(s.Parent, url, $$"""{ "enforced": false, "unlockWhen": {{WhenOpen}} }""");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task Another_author_cannot_change_or_validate_my_blueprint()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var id = (await Body(await Connect(s, s.HallId, s.BoxId, enforced: true, WhenOpen))).GetProperty("id").GetGuid();
        using var other = await factory.CreateAuthorClientAsync("Someone Else");

        var change = await Put(other, $"/api/hunts/{s.HuntId}/connections/{id}", """{ "enforced": false }""");
        var validate = await other.GetAsync($"/api/hunts/{s.HuntId}/validation", Ct);
        using var anonymous = factory.CreateClient();
        var visitor = await anonymous.GetAsync($"/api/hunts/{s.HuntId}/validation", Ct);

        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, validate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, visitor.StatusCode);
        var read = await Body(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}", Ct));
        Assert.True(read.GetProperty("connections")[0].GetProperty("enforced").GetBoolean());
    }

    // --- the validator ---

    [Fact]
    public async Task The_validation_endpoint_reports_what_the_validator_finds()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var never = """{ "type": "state", "ref": { "scope": "hunt", "name": "never-set" }, "value": true }""";
        var connection = (await Body(await Connect(s, s.HallId, s.BoxId, enforced: true, never))).GetProperty("id").GetGuid();

        var issues = (await Body(await s.Parent.GetAsync($"/api/hunts/{s.HuntId}/validation", Ct))).GetProperty("issues");

        var codes = issues.EnumerateArray().Select(i => (i.GetProperty("code").GetString(), i.GetProperty("severity").GetString())).ToArray();
        Assert.Contains(("connection.lock.unsatisfiable", "warning"), codes);
        Assert.Contains(("item.unknown", "warning"), codes); // the fixture hands out "nøgle" without defining it
        var lockIssue = issues.EnumerateArray().Single(i => i.GetProperty("code").GetString() == "connection.lock.unsatisfiable");
        Assert.Equal(connection.ToString(), lockIssue.GetProperty("subject").GetString());
    }

    // --- playing ---

    [Fact]
    public async Task A_phone_cannot_open_a_locked_or_unreachable_scene_by_scanning_its_card_and_is_not_told_the_rule()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var attic = await s.AddScene("Loftet");
        Assert.Equal(HttpStatusCode.Created, (await Connect(s, s.HallId, s.BoxId, enforced: true, WhenOpen)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Connect(s, s.BoxId, attic, enforced: true)).StatusCode);
        await s.Refresh();
        await s.StartSession();
        var phone = await s.JoinAsync(); // lands in the start scene, the hall

        // The attic can only be entered from the box, so scanning it from the hall is the wrong way in.
        var wrongWay = await phone.Open(s.Cards[attic]);
        Assert.Equal(HttpStatusCode.Conflict, wrongWay.StatusCode);
        Assert.Equal("play.scene.not-reachable", await ErrorCode(wrongWay));
        Assert.Equal(s.HallId.ToString(), (await phone.CurrentView()).GetProperty("scene").GetProperty("id").GetString());

        // From the hall the way to the box exists but is locked until the gate is solved.
        var locked = await phone.Open(s.BoxCard);
        var lockedText = await locked.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Equal("play.scene.locked", JsonDocument.Parse(lockedText).RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("hunt/open", lockedText);
        Assert.DoesNotContain("unlockWhen", lockedText);
        Assert.Equal(s.HallId.ToString(), (await phone.CurrentView()).GetProperty("scene").GetProperty("id").GetString());

        (await phone.Attempt("gate", PlayScenario.Answer)).EnsureSuccessStatusCode();
        (await phone.Open(s.BoxCard)).EnsureSuccessStatusCode();
        Assert.Equal(s.BoxId.ToString(), (await phone.CurrentView()).GetProperty("scene").GetProperty("id").GetString());
    }

    [Fact]
    public async Task The_messages_are_in_the_language_of_the_request()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        Assert.Equal(HttpStatusCode.Created, (await Connect(s, s.HallId, s.BoxId, enforced: true, WhenOpen)).StatusCode);
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();

        async Task<JsonElement> Scan(string language)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/play/open") { Content = JsonContent.Create(new { token = s.BoxCard }) };
            request.Headers.TryAddWithoutValidation("Accept-Language", language);
            return await Body(await phone.Client.SendAsync(request, Ct)); // the phone's own headers are applied by the client
        }

        var english = await Scan("en");
        var danish = await Scan("da");

        Assert.Equal("play.scene.locked", english.GetProperty("code").GetString());
        Assert.Equal("That way is locked for now.", english.GetProperty("detail").GetString());
        Assert.Equal("Den vej er låst indtil videre.", danish.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_game_in_progress_keeps_the_connections_it_started_with()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        var id = (await Body(await Connect(s, s.HallId, s.BoxId, enforced: true))).GetProperty("id").GetGuid();
        await s.StartSession();
        var phone = await s.JoinAsync();
        (await phone.Open(s.HallCard)).EnsureSuccessStatusCode();

        // The author removes the connection afterwards: the running game still plays by the old plan.
        Assert.Equal(HttpStatusCode.NoContent, (await s.Parent.DeleteAsync($"/api/hunts/{s.HuntId}/connections/{id}", Ct)).StatusCode);

        (await phone.Open(s.BoxCard)).EnsureSuccessStatusCode(); // the connection it started with lets it through
    }
}

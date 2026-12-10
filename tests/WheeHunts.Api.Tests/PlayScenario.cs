using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>
/// A whole game set up through the real API, the way a parent would: a hunt with two scenes, a puzzle and rules (its cards
/// are made as the scenes are), and a running session with a join code.
/// </summary>
internal sealed class PlayScenario
{
    public const string Answer = "JULEAND";

    private readonly ApiFactory _factory;

    private PlayScenario(ApiFactory factory) => _factory = factory;

    public HttpClient Parent { get; private set; } = null!;

    public Guid HallId { get; private set; }

    public Guid BoxId { get; private set; }

    public Guid HuntId { get; private set; }

    public Guid SessionId { get; private set; }

    public string JoinCode { get; private set; } = null!;

    /// <summary>The secret in the hunt's "new session" QR code.</summary>
    public string StartToken { get; private set; } = null!;

    /// <summary>The token printed on each scene's card.</summary>
    public Dictionary<Guid, string> Cards { get; } = [];

    public string HallCard => Cards[HallId];

    public string BoxCard => Cards[BoxId];

    /// <summary>The short code typed when a card will not scan, per scene.</summary>
    public Dictionary<Guid, string> Codes { get; } = [];

    public string HallCode => Codes[HallId];

    public static async Task<PlayScenario> CreateAsync(ApiFactory factory, bool twoCharacters = false, bool startSession = true)
    {
        var s = new PlayScenario(factory) { Parent = await factory.CreateAuthorClientAsync("Mette") };

        s.HuntId = (await Json(await s.Post("/api/hunts", new { title = "Julejagt", language = "da" })))
            .GetProperty("id").GetGuid();
        s.HallId = await s.AddScene("Hallen");
        s.BoxId = await s.AddScene("Kassen");

        await s.PutOk($"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks", $$"""
            [ { "id": "intro", "type": "text", "config": { "text": "Velkommen", "style": "heading" } },
              { "id": "gate", "type": "code-word", "config": { "answer": "{{Answer}}", "prompt": "Hvilket ord?" } },
              { "id": "secret", "type": "text", "config": { "text": "Skjult indtil porten åbner" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true } } ]
            """);
        await s.PutOk($"/api/hunts/{s.HuntId}/scenes/{s.BoxId}/blocks",
            """[ { "id": "box-text", "type": "text", "config": { "text": "En kasse" } } ]""");

        await s.PutOk($"/api/hunts/{s.HuntId}/rules", $$"""
            { "interactions": [
              { "id": "solve", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                "effects": [
                  { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": true },
                  { "type": "reveal", "kind": "text", "content": "Døren åbner" },
                  { "type": "createItem", "item": "nøgle" } ] },
              { "id": "enter-box", "on": { "type": "sceneOpened", "scene": "{{s.BoxId}}" },
                "effects": [ { "type": "reveal", "kind": "letter", "content": "K" } ] },
              { "id": "use-key", "on": { "type": "itemUsed", "item": "nøgle", "on": { "scene": "{{s.HallId}}" } },
                "effects": [ { "type": "consumeItem", "item": "nøgle" }, { "type": "reveal", "kind": "text", "content": "Klik" } ] }
            ] }
            """);

        if (twoCharacters)
        {
            await s.PutOk($"/api/hunts/{s.HuntId}/characters", """
                [ { "id": "thief", "name": "Tyven", "attributes": { "role": "thief" } },
                  { "id": "priest", "name": "Præsten" } ]
                """);
        }

        await s.Refresh();
        if (startSession) await s.StartSession();
        return s;
    }

    /// <summary>Reads the hunt again: its cards and its "new session" token.</summary>
    public async Task<JsonElement> Refresh()
    {
        var hunt = await Json(await Parent.GetAsync($"/api/hunts/{HuntId}", TestContext.Current.CancellationToken));
        StartToken = hunt.GetProperty("startToken").GetString()!;
        ReadCards(hunt);
        return hunt;
    }

    public async Task StartSession()
    {
        var session = await Json(await Post($"/api/hunts/{HuntId}/sessions", new { }));
        SessionId = session.GetProperty("id").GetGuid();
        JoinCode = session.GetProperty("joinCode").GetString()!;
    }

    public void ReadCards(JsonElement hunt)
    {
        Cards.Clear();
        Codes.Clear();
        foreach (var entry in hunt.GetProperty("entryPoints").EnumerateArray())
        {
            Cards[entry.GetProperty("sceneId").GetGuid()] = entry.GetProperty("token").GetString()!;
            Codes[entry.GetProperty("sceneId").GetGuid()] = entry.GetProperty("code").GetString()!;
        }
    }

    /// <summary>A new blueprint of the author's with one scene: where only public images are allowed.</summary>
    public async Task<(Guid Blueprint, Guid Scene)> NewBlueprintWithScene(string title = "Fragment")
    {
        var blueprint = (await Json(await Post("/api/blueprints", new { title, language = "da" }))).GetProperty("id").GetGuid();
        var scene = (await Json(await Post($"/api/blueprints/{blueprint}/scenes", new { title = "Scene", medium = "Virtual" })))
            .GetProperty("id").GetGuid();
        return (blueprint, scene);
    }

    public async Task<Guid> AddScene(string title)
    {
        var response = await Post($"/api/hunts/{HuntId}/scenes", new { title, medium = "Virtual" });
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    public async Task<Phone> JoinAsync(string? code = null, string? character = null)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/play/join", new { joinCode = code ?? JoinCode }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var token = (await Json(response)).GetProperty("deviceToken").GetString()!;
        var phone = new Phone(client, token);
        if (character is not null) (await phone.Choose(character)).EnsureSuccessStatusCode();
        return phone;
    }

    /// <summary>A phone scans the hunt's "new session" QR code (the secret in <paramref name="token"/>, by default the right one).</summary>
    public Task<HttpResponseMessage> Scan(HttpClient client, string? token = null) =>
        client.PostAsJsonAsync("/api/play/start", new { token = token ?? StartToken }, TestContext.Current.CancellationToken);

    /// <summary>The phone a successful start or join made: the client with the device token from the response.</summary>
    public static async Task<Phone> PhoneFrom(HttpClient client, HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return new Phone(client, (await Json(response)).GetProperty("deviceToken").GetString()!);
    }

    public Task<HttpResponseMessage> Post(string url, object body) =>
        Parent.PostAsJsonAsync(url, body, TestContext.Current.CancellationToken);

    public async Task PutOk(string url, string json)
    {
        var response = await Parent.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, $"PUT {url} -> {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode || text.Length > 0, $"Unexpected empty {(int)response.StatusCode}.");
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}

/// <summary>One kid's phone: an anonymous client that sends its device token.</summary>
internal sealed class Phone
{
    public Phone(HttpClient client, string token)
    {
        Client = client;
        Token = token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Device", token);
    }

    public HttpClient Client { get; }

    public string Token { get; }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public Task<HttpResponseMessage> View() => Client.GetAsync("/api/play/session", Ct);

    public Task<HttpResponseMessage> Choose(string characterId) =>
        Client.PutAsJsonAsync("/api/play/character", new { characterId }, Ct);

    public Task<HttpResponseMessage> Open(string card) => Client.PostAsJsonAsync("/api/play/open", new { token = card }, Ct);

    public Task<HttpResponseMessage> Attempt(string blockId, object? input) =>
        Client.PostAsJsonAsync($"/api/play/puzzles/{blockId}/attempt", new { input }, Ct);

    public Task<HttpResponseMessage> Take(string item, int? count = null) =>
        Client.PostAsJsonAsync("/api/play/items/take", new { item, count }, Ct);

    public Task<HttpResponseMessage> Drop(string item, int? count = null) =>
        Client.PostAsJsonAsync("/api/play/items/drop", new { item, count }, Ct);

    public Task<HttpResponseMessage> Use(string item, string? puzzleId = null, Guid? sceneId = null) =>
        Client.PostAsJsonAsync("/api/play/items/use", new { item, puzzleId, sceneId = sceneId?.ToString() }, Ct);

    /// <summary>The current view (the body of GET /session).</summary>
    public async Task<JsonElement> CurrentView() => await PlayScenario.Json(await View());

    public static string[] BlockIds(JsonElement view) =>
        view.GetProperty("scene").GetProperty("blocks").EnumerateArray().Select(b => b.GetProperty("id").GetString()!).ToArray();
}

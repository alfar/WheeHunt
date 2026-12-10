using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WheeHunts.Infrastructure;

namespace WheeHunts.Api.Tests;

/// <summary>What the kids' phones do: join with a code, scan cards, solve things, pick things up.</summary>
public class PlayApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private static async Task<string> Code(HttpResponseMessage r) => (await Json(r)).GetProperty("code").GetString()!;

    private static JsonElement View(JsonElement actionResponse) => actionResponse.GetProperty("view");

    private static string[] Journal(JsonElement view) =>
        view.GetProperty("journal").EnumerateArray().Select(j => j.GetProperty("content").GetString()!).ToArray();

    // --- Joining ---

    [Fact]
    public async Task A_phone_joins_with_the_code_and_gets_a_token_and_its_first_view()
    {
        var s = await PlayScenario.CreateAsync(factory);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/play/join", new { joinCode = s.JoinCode }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var joined = await Json(response);
        Assert.True(joined.GetProperty("deviceToken").GetString()!.Length >= 43);
        var view = joined.GetProperty("view");
        Assert.Equal("Active", view.GetProperty("status").GetString());
        Assert.Equal("Julejagt", view.GetProperty("title").GetString());
        // Joining is the one scan to play: the phone is already in the start scene (the first one made).
        Assert.Equal(s.HallId.ToString(), view.GetProperty("scene").GetProperty("id").GetString());
        Assert.Equal("Holdet", view.GetProperty("character").GetProperty("name").GetString()); // the one implicit team character
    }

    [Theory]
    [InlineData("lower")]
    [InlineData("spaced")]
    [InlineData("dashed")]
    public async Task The_code_works_however_it_is_typed(string style)
    {
        var s = await PlayScenario.CreateAsync(factory);
        var typed = style switch
        {
            "lower" => s.JoinCode.ToLowerInvariant(),
            "spaced" => $" {s.JoinCode[..3]} {s.JoinCode[3..]} ",
            _ => $"{s.JoinCode[..3]}-{s.JoinCode[3..]}",
        };

        var phone = await s.JoinAsync(typed);

        Assert.Equal(HttpStatusCode.OK, (await phone.View()).StatusCode);
    }

    [Fact]
    public async Task A_wrong_code_is_not_found_and_says_so_in_danish()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/play/join", new { joinCode = "ZZZZZZ" }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("play.join.invalid", problem.GetProperty("code").GetString());
        Assert.Equal("Der findes intet spil med den kode.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_code_of_an_ended_game_looks_exactly_like_a_wrong_code()
    {
        var s = await PlayScenario.CreateAsync(factory);
        await s.Parent.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/play/join", new { joinCode = s.JoinCode }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("play.join.invalid", await Code(response));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    public async Task A_blank_or_nonsense_code_is_not_found(string code)
    {
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/play/join", new { joinCode = code }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Joining_is_rate_limited_per_client()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("Play:JoinPermitsPerMinute", "2"));
        using var client = limited.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/play/join", new { joinCode = "AAAAAA" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/play/join", new { joinCode = "AAAAAB" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/play/join", new { joinCode = "AAAAAC" }, Ct)).StatusCode);
    }

    [Fact]
    public async Task Only_a_hash_of_the_device_token_is_stored()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WheeHuntsDbContext>();
        var session = await db.Sessions.AsNoTracking().Include(x => x.Devices).SingleAsync(x => x.Id == s.SessionId, Ct);

        var stored = Assert.Single(session.Devices).TokenHash;
        Assert.NotEqual(phone.Token, stored);
        Assert.DoesNotContain(phone.Token, stored);
    }

    // --- Authentication of a phone ---

    [Fact]
    public async Task Every_play_endpoint_needs_a_valid_device_token()
    {
        var s = await PlayScenario.CreateAsync(factory);
        using var anonymous = factory.CreateClient();
        using var wrong = factory.CreateClient();
        wrong.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Device", new string('x', 43));
        using var bearer = factory.CreateClient();
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await s.JoinAsync()).Token);

        foreach (var client in new[] { anonymous, wrong, bearer })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/play/session", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/play/open", new { token = s.HallCard }, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/play/puzzles/gate/attempt", new { input = "x" }, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/play/items/take", new { item = "x" }, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/play/character", new { characterId = "team" }, Ct)).StatusCode);
        }
    }

    [Fact]
    public async Task An_author_cookie_is_not_a_device_token()
    {
        var s = await PlayScenario.CreateAsync(factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await s.Parent.GetAsync("/api/play/session", Ct)).StatusCode);
    }

    // --- Playing ---

    [Fact]
    public async Task Scanning_a_card_shows_the_scene_without_any_answer_or_author_notes()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();

        var response = await phone.Open(s.HallCard);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var view = View(JsonDocument.Parse(text).RootElement);
        Assert.Equal(["intro", "gate"], Phone.BlockIds(view)); // "secret" is hidden until the gate opens
        Assert.Equal("Velkommen", view.GetProperty("scene").GetProperty("blocks")[0].GetProperty("content").GetProperty("text").GetString());
        Assert.Equal("Hvilket ord?", view.GetProperty("scene").GetProperty("blocks")[1].GetProperty("content").GetProperty("prompt").GetString());

        Assert.DoesNotContain(PlayScenario.Answer, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Hallen", text); // the scene's title is for authors
        Assert.DoesNotContain("answer", text);
        Assert.DoesNotContain("interactions", text); // rules never reach the phone
    }

    [Fact]
    public async Task A_card_from_another_hunt_does_not_open_anything_here()
    {
        var mine = await PlayScenario.CreateAsync(factory);
        var other = await PlayScenario.CreateAsync(factory);
        var phone = await mine.JoinAsync();

        var response = await phone.Open(other.HallCard);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("play.entry.unknown", await Code(response));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" - ")]
    public async Task A_typed_code_opens_the_same_scene_as_the_card(string noise)
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();

        // Typed in lower case with a dash and spaces, the way a person copies it off paper.
        var typed = s.HallCode.ToLowerInvariant().Insert(4, "-") + noise.Trim();
        var response = await phone.Open($" {typed} ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var view = View(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement);
        Assert.Equal(["intro", "gate"], Phone.BlockIds(view));
    }

    [Fact]
    public async Task A_code_from_another_hunt_is_not_found_even_when_it_is_valid_there()
    {
        var mine = await PlayScenario.CreateAsync(factory);
        var other = await PlayScenario.CreateAsync(factory);
        var phone = await mine.JoinAsync();

        var response = await phone.Open(other.HallCode);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("play.entry.unknown", await Code(response));
    }

    [Fact]
    public async Task The_code_needs_a_joined_phone_like_the_token_does()
    {
        var s = await PlayScenario.CreateAsync(factory);
        using var stranger = factory.CreateClient();

        var response = await stranger.PostAsJsonAsync("/api/play/open", new { token = s.HallCode }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nope")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA")]
    public async Task An_unknown_card_is_not_found(string card)
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await phone.Open(card)).StatusCode);
    }

    [Fact]
    public async Task Solving_the_puzzle_reveals_content_unhides_a_block_and_drops_an_item_on_the_floor()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);

        var wrong = await phone.Attempt("gate", "FORKERT");
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        var wrongBody = await Json(wrong);
        Assert.Equal("wrong", wrongBody.GetProperty("attempt").GetProperty("status").GetString());
        Assert.Equal("wrong", wrongBody.GetProperty("attempt").GetProperty("feedback").GetString());
        Assert.Equal(["intro", "gate"], Phone.BlockIds(View(wrongBody)));

        var solved = await Json(await phone.Attempt("gate", "  juleand "));
        Assert.Equal("solved", solved.GetProperty("attempt").GetProperty("status").GetString());
        var view = View(solved);
        Assert.Equal(["intro", "gate", "secret"], Phone.BlockIds(view));
        Assert.True(view.GetProperty("scene").GetProperty("blocks")[1].GetProperty("solved").GetBoolean());
        Assert.Contains("Døren åbner", Journal(view));
        Assert.Equal("nøgle", view.GetProperty("sceneItems")[0].GetProperty("item").GetString());
    }

    [Fact]
    public async Task Solving_twice_is_harmless()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);
        await phone.Attempt("gate", PlayScenario.Answer);

        var again = await Json(await phone.Attempt("gate", PlayScenario.Answer));

        Assert.Equal("already-solved", again.GetProperty("attempt").GetProperty("feedback").GetString());
        Assert.Single(Journal(View(again)), "Døren åbner");
        Assert.Equal(1, View(again).GetProperty("sceneItems")[0].GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Attempts_that_make_no_sense_are_rejected()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();

        // A puzzle that is not in the scene the phone is in (it joined into the hall).
        var early = await phone.Attempt("no-such-puzzle", "x");
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("play.puzzle.not-here", await Code(early));

        var number = await phone.Attempt("gate", 42);
        Assert.Equal(HttpStatusCode.BadRequest, number.StatusCode);
        Assert.Equal("play.attempt.invalid", await Code(number));

        var nothing = await phone.Attempt("gate", null);
        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);

        var display = await phone.Attempt("intro", "x");
        Assert.Equal("play.puzzle.not-interactive", await Code(display));

        var hidden = await phone.Attempt("secret", "x");
        Assert.Equal("play.puzzle.not-here", await Code(hidden));

        var elsewhere = await phone.Attempt("box-text", "x");
        Assert.Equal("play.puzzle.not-here", await Code(elsewhere));

        var unknown = await phone.Attempt("nope", "x");
        Assert.Equal("play.puzzle.not-here", await Code(unknown));
    }

    [Fact]
    public async Task Items_are_taken_dropped_and_used()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);
        await phone.Attempt("gate", PlayScenario.Answer);

        var taken = View(await Json(await phone.Take("nøgle")));
        Assert.Equal("nøgle", taken.GetProperty("inventory")[0].GetProperty("item").GetString());
        Assert.Equal(0, taken.GetProperty("sceneItems").GetArrayLength());

        var dropped = View(await Json(await phone.Drop("nøgle")));
        Assert.Equal(0, dropped.GetProperty("inventory").GetArrayLength());
        Assert.Equal(1, dropped.GetProperty("sceneItems").GetArrayLength());

        await phone.Take("nøgle");
        var used = View(await Json(await phone.Use("nøgle", sceneId: s.HallId)));
        Assert.Equal(0, used.GetProperty("inventory").GetArrayLength()); // the rule consumed it
        Assert.Contains("Klik", Journal(used));
    }

    [Fact]
    public async Task Taking_what_is_not_there_is_a_conflict_with_a_danish_message()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);

        var response = await phone.Take("drage");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("play.items.unavailable", problem.GetProperty("code").GetString());
        Assert.Equal("Tingen er ikke tilgængelig.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Using_an_item_needs_a_target_and_the_item()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);

        Assert.Equal("play.attempt.invalid", await Code(await phone.Use("nøgle")));
        Assert.Equal("play.items.unavailable", await Code(await phone.Use("nøgle", sceneId: s.HallId)));
    }

    [Fact]
    public async Task Play_errors_follow_the_accept_language_header()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        phone.Client.DefaultRequestHeaders.Add("Accept-Language", "en");
        await phone.Open(s.HallCard);

        var problem = await Json(await phone.Take("dragon"));

        Assert.Equal("That item is not available.", problem.GetProperty("detail").GetString());
    }

    // --- Characters ---

    [Fact]
    public async Task With_several_characters_a_phone_must_choose_one_first()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true);
        var phone = await s.JoinAsync();

        var view = await phone.CurrentView();
        Assert.Equal(JsonValueKind.Null, view.GetProperty("character").ValueKind);
        Assert.Equal(["Tyven", "Præsten"], view.GetProperty("characters").EnumerateArray().Select(c => c.GetProperty("name").GetString()));

        var early = await phone.Open(s.HallCard);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("play.character.required", await Code(early));

        var chosen = View(await Json(await phone.Choose("thief")));
        Assert.Equal("Tyven", chosen.GetProperty("character").GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await phone.Open(s.HallCard)).StatusCode);
    }

    [Fact]
    public async Task Choosing_a_character_that_does_not_exist_is_rejected()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true);
        var phone = await s.JoinAsync();

        var response = await phone.Choose("wizard");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("play.character.unknown", await Code(response));
    }

    [Fact]
    public async Task Characters_have_separate_inventories_but_share_the_floor_and_the_puzzles()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true);
        var tyven = await s.JoinAsync(character: "thief");
        var praest = await s.JoinAsync(character: "priest");
        await tyven.Open(s.HallCard);
        await praest.Open(s.HallCard);

        await tyven.Attempt("gate", PlayScenario.Answer);
        await tyven.Take("nøgle");

        var priestView = await praest.CurrentView();
        Assert.Equal(0, priestView.GetProperty("inventory").GetArrayLength());
        Assert.Equal(0, priestView.GetProperty("sceneItems").GetArrayLength()); // taken from the shared floor
        Assert.True(priestView.GetProperty("scene").GetProperty("blocks")[1].GetProperty("solved").GetBoolean()); // solved for all
        Assert.Equal("play.items.unavailable", await Code(await praest.Take("nøgle")));
    }

    // --- Sharing between phones, and polling ---

    [Fact]
    public async Task What_one_phone_does_the_other_phones_see_when_they_poll()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var mette = await s.JoinAsync();
        var jens = await s.JoinAsync();
        await mette.Open(s.HallCard);
        await jens.Open(s.HallCard);

        await mette.Attempt("gate", PlayScenario.Answer);

        var view = await jens.CurrentView();
        Assert.Equal(["intro", "gate", "secret"], Phone.BlockIds(view));
        Assert.Contains("Døren åbner", Journal(view));
    }

    [Fact]
    public async Task A_poll_that_changes_nothing_costs_a_304_and_a_change_gives_a_new_etag()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);

        var first = await phone.View();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var etag = first.Headers.ETag!;
        Assert.Contains("no-cache", first.Headers.CacheControl!.ToString());

        using var same = new HttpRequestMessage(HttpMethod.Get, "/api/play/session");
        same.Headers.IfNoneMatch.Add(etag);
        var notModified = await phone.Client.SendAsync(same, Ct);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.Equal(etag, notModified.Headers.ETag);

        await phone.Attempt("gate", PlayScenario.Answer);

        using var changed = new HttpRequestMessage(HttpMethod.Get, "/api/play/session");
        changed.Headers.IfNoneMatch.Add(etag);
        var fresh = await phone.Client.SendAsync(changed, Ct);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        Assert.NotEqual(etag, fresh.Headers.ETag);
    }

    [Fact]
    public async Task Phones_with_different_characters_get_different_etags_for_the_same_game_version()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true);
        var tyven = await s.JoinAsync(character: "thief");
        var praest = await s.JoinAsync(character: "priest");

        var a = (await tyven.View()).Headers.ETag;
        var b = (await praest.View()).Headers.ETag;

        Assert.NotEqual(a, b);
    }

    // --- Concurrency ---

    [Fact]
    public async Task Phones_acting_at_the_same_moment_never_lose_each_others_changes()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phones = new List<Phone>();
        for (var i = 0; i < 5; i++) phones.Add(await s.JoinAsync());

        // Five phones scan the box card at once. Each scan reveals a letter; a lost update would lose one.
        var responses = await Task.WhenAll(phones.Select(p => p.Open(s.BoxCard)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var view = await phones[0].CurrentView();
        Assert.Equal(5, view.GetProperty("journal").GetArrayLength());
        Assert.Equal([1, 2, 3, 4, 5], view.GetProperty("journal").EnumerateArray().Select(j => j.GetProperty("seq").GetInt32()).Order());
    }

    [Fact]
    public async Task Two_phones_grabbing_the_only_item_at_once_get_it_exactly_once()
    {
        var s = await PlayScenario.CreateAsync(factory, twoCharacters: true);
        var tyven = await s.JoinAsync(character: "thief");
        var praest = await s.JoinAsync(character: "priest");
        await tyven.Open(s.HallCard);
        await praest.Open(s.HallCard);
        await tyven.Attempt("gate", PlayScenario.Answer); // one key on the floor

        var responses = await Task.WhenAll(tyven.Take("nøgle"), praest.Take("nøgle"));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var held = new[] { await tyven.CurrentView(), await praest.CurrentView() }
            .Sum(v => v.GetProperty("inventory").EnumerateArray().Sum(i => i.GetProperty("count").GetInt32()));
        Assert.Equal(1, held);
    }

    [Fact]
    public async Task Two_phones_solving_the_same_puzzle_at_once_fire_its_rules_once()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var a = await s.JoinAsync();
        var b = await s.JoinAsync();
        await a.Open(s.HallCard);
        await b.Open(s.HallCard);

        var responses = await Task.WhenAll(a.Attempt("gate", PlayScenario.Answer), b.Attempt("gate", PlayScenario.Answer));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var view = await a.CurrentView();
        Assert.Single(Journal(view), "Døren åbner");
        Assert.Equal(1, view.GetProperty("sceneItems")[0].GetProperty("count").GetInt32());
    }

    // --- The game as it was started, and ending it ---

    [Fact]
    public async Task Editing_the_blueprint_does_not_change_a_game_in_progress_but_a_new_game_gets_the_edit()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);

        await s.PutOk($"/api/hunts/{s.HuntId}/scenes/{s.HallId}/blocks",
            """[ { "id": "intro", "type": "text", "config": { "text": "Ændret" } } ]""");

        var running = await phone.CurrentView();
        Assert.Equal(["intro", "gate"], Phone.BlockIds(running));
        Assert.Equal("Velkommen", running.GetProperty("scene").GetProperty("blocks")[0].GetProperty("content").GetProperty("text").GetString());

        await s.StartSession();
        var fresh = await s.JoinAsync();
        var opened = View(await Json(await fresh.Open(s.HallCard)));
        Assert.Equal(["intro"], Phone.BlockIds(opened));
        Assert.Equal("Ændret", opened.GetProperty("scene").GetProperty("blocks")[0].GetProperty("content").GetProperty("text").GetString());
    }

    [Fact]
    public async Task Games_on_the_same_hunt_are_independent_and_the_cards_keep_working()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var first = await s.JoinAsync();
        await first.Open(s.HallCard);
        await first.Attempt("gate", PlayScenario.Answer);
        var cardBefore = s.HallCard;

        await s.StartSession(); // the reset between play-throughs: a fresh game, same printed cards
        var second = await s.JoinAsync();
        var view = View(await Json(await second.Open(cardBefore)));

        Assert.Equal(["intro", "gate"], Phone.BlockIds(view)); // not solved here
        Assert.Equal(0, view.GetProperty("journal").GetArrayLength());
        Assert.Contains("Døren åbner", Journal(await first.CurrentView())); // the first game is untouched
    }

    [Fact]
    public async Task An_ended_game_can_still_be_looked_at_but_nothing_can_be_done_in_it()
    {
        var s = await PlayScenario.CreateAsync(factory);
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);
        await phone.Attempt("gate", PlayScenario.Answer);

        await s.Parent.PostAsync($"/api/sessions/{s.SessionId}/end", null, Ct);

        var view = await phone.CurrentView();
        Assert.Equal("Ended", view.GetProperty("status").GetString());
        Assert.Contains("Døren åbner", Journal(view)); // the story so far is still there

        foreach (var response in new[] { await phone.Open(s.BoxCard), await phone.Attempt("gate", "x"), await phone.Take("nøgle"), await phone.Drop("nøgle") })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("play.session.ended", await Code(response));
        }
    }

    [Fact]
    public async Task A_game_has_room_for_a_limited_number_of_phones()
    {
        var s = await PlayScenario.CreateAsync(factory);
        for (var i = 0; i < 20; i++) await s.JoinAsync();
        using var late = factory.CreateClient();

        var response = await late.PostAsJsonAsync("/api/play/join", new { joinCode = s.JoinCode }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("play.session.full", await Code(response));
    }

    [Fact]
    public async Task The_parent_sees_how_many_phones_have_joined()
    {
        var s = await PlayScenario.CreateAsync(factory);
        await s.JoinAsync();
        await s.JoinAsync();
        await s.JoinAsync();

        var session = await Json(await s.Parent.GetAsync($"/api/sessions/{s.SessionId}", Ct));

        Assert.Equal(3, session.GetProperty("deviceCount").GetInt32());
    }
}

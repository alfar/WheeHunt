using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace WheeHunts.Api.Tests;

/// <summary>The phase 4 puzzle types end to end: authored through the API, played from phones, round state in the database.</summary>
public class PuzzleApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Blocks = """
        [ { "id": "card", "type": "hint-card", "config": { "text": "Kig under den røde potte", "image": { "kind": "url", "url": "https://example.com/pot.png" }, "imageAlt": "En rød potte" } },
          { "id": "lamp", "type": "morse-lamp", "config": { "message": "hemmelig", "unitMs": 200 } },
          { "id": "simon", "type": "sequence-memory", "config": { "pads": 4, "sequence": [2, 0, 3] } },
          { "id": "wires", "type": "wire-cut", "config": { "wires": ["red", "blue", "yellow"], "cutOrder": [1, 2] } },
          { "id": "mix", "type": "colour-match", "config": { "target": "#336699", "tolerance": 10 } } ]
        """;

    private static Task<JsonElement> Json(HttpResponseMessage r) => PlayScenario.Json(r);

    private async Task<(PlayScenario Scenario, Phone Phone)> StartAsync()
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);
        await s.PutOk($"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks", Blocks);
        await s.StartSession();
        var phone = await s.JoinAsync();
        await phone.Open(s.HallCard);
        return (s, phone);
    }

    private static JsonElement Block(JsonElement actionResponse, string id) =>
        actionResponse.GetProperty("view").GetProperty("scene").GetProperty("blocks").EnumerateArray()
            .Single(b => b.GetProperty("id").GetString() == id);

    private static string Status(JsonElement actionResponse) => actionResponse.GetProperty("attempt").GetProperty("status").GetString()!;

    [Fact]
    public async Task The_phone_sees_what_each_type_chooses_to_show_and_no_answers()
    {
        var (_, phone) = await StartAsync();

        var text = await (await phone.View()).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("Kig under den røde potte", text);
        Assert.Contains("\"units\"", text);
        Assert.DoesNotContain("hemmelig", text);
        Assert.DoesNotContain("cutOrder", text);
        Assert.DoesNotContain("336699", text);
        Assert.DoesNotContain("tolerance", text);
    }

    [Fact]
    public async Task Sequence_memory_keeps_its_round_in_the_session_and_every_phone_shares_it()
    {
        var (s, phone) = await StartAsync();
        var other = await s.JoinAsync();
        await other.Open(s.HallCard);

        var first = await Json(await phone.Attempt("simon", new[] { 2 }));
        Assert.Equal("progress", Status(first));
        Assert.Equal(2, Block(first, "simon").GetProperty("content").GetProperty("round").GetInt32());

        var seenByOther = await Json(await other.View());
        Assert.Equal(2, seenByOther.GetProperty("scene").GetProperty("blocks").EnumerateArray()
            .Single(b => b.GetProperty("id").GetString() == "simon").GetProperty("content").GetProperty("round").GetInt32());

        var mistake = await Json(await other.Attempt("simon", new[] { 2, 1 }));
        Assert.Equal("wrong", Status(mistake));
        Assert.Equal(1, Block(mistake, "simon").GetProperty("content").GetProperty("round").GetInt32());

        await phone.Attempt("simon", new[] { 2 });
        await phone.Attempt("simon", new[] { 2, 0 });
        var solved = await Json(await phone.Attempt("simon", new[] { 2, 0, 3 }));
        Assert.Equal("solved", Status(solved));
        Assert.True(Block(solved, "simon").GetProperty("solved").GetBoolean());
    }

    [Fact]
    public async Task Wire_cut_remembers_cuts_and_a_wrong_cut_resets_them()
    {
        var (_, phone) = await StartAsync();

        var cut = await Json(await phone.Attempt("wires", 1));
        Assert.Equal("progress", Status(cut));
        Assert.Equal([1], Block(cut, "wires").GetProperty("content").GetProperty("cut").EnumerateArray().Select(e => e.GetInt32()).ToArray());

        var boom = await Json(await phone.Attempt("wires", 0));
        Assert.Equal("wrong", Status(boom));
        Assert.Empty(Block(boom, "wires").GetProperty("content").GetProperty("cut").EnumerateArray());

        await phone.Attempt("wires", 1);
        Assert.Equal("solved", Status(await Json(await phone.Attempt("wires", 2))));
    }

    [Fact]
    public async Task Colour_match_accepts_a_close_mix_and_rejects_a_far_one()
    {
        var (_, phone) = await StartAsync();

        Assert.Equal("wrong", Status(await Json(await phone.Attempt("mix", new { r = 0, g = 0, b = 0 }))));
        Assert.Equal("solved", Status(await Json(await phone.Attempt("mix", new { r = 52, g = 100, b = 155 }))));
    }

    [Fact]
    public async Task Malformed_attempts_are_rejected_with_a_localised_400_and_change_nothing()
    {
        var (_, phone) = await StartAsync();

        foreach (var (block, input) in new (string, object?)[]
                 { ("simon", "text"), ("simon", new[] { 9 }), ("wires", 99), ("wires", "1"), ("mix", new { r = 1 }), ("mix", "#336699") })
        {
            var response = await phone.Attempt(block, input);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("play.attempt.invalid", (await Json(response)).GetProperty("code").GetString());
        }

        Assert.Equal(1, Block(await WrapView(phone), "simon").GetProperty("content").GetProperty("round").GetInt32());
    }

    private static async Task<JsonElement> WrapView(Phone phone)
    {
        // The view endpoint returns the view itself; the action endpoints wrap it, so wrap it here for Block().
        var view = await (await phone.View()).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var doc = JsonDocument.Parse("{ \"view\": " + view + " }");
        return doc.RootElement.Clone();
    }

    [Theory]
    [InlineData("""[ { "id": "a", "type": "morse-lamp", "config": { "message": "no!" } } ]""")]
    [InlineData("""[ { "id": "a", "type": "sequence-memory", "config": { "pads": 4, "sequence": [7] } } ]""")]
    [InlineData("""[ { "id": "a", "type": "wire-cut", "config": { "wires": ["red", "pink"], "cutOrder": [0] } } ]""")]
    [InlineData("""[ { "id": "a", "type": "colour-match", "config": { "target": "blue" } } ]""")]
    [InlineData("""[ { "id": "a", "type": "hint-card", "config": { "text": "x", "image": { "kind": "url", "url": "javascript:alert(1)" }, "imageAlt": "x" } } ]""")]
    public async Task The_author_cannot_save_an_invalid_puzzle(string blocks)
    {
        var s = await PlayScenario.CreateAsync(factory, startSession: false);

        var response = await s.Parent.PutAsync(
            $"/api/blueprints/{s.BlueprintId}/scenes/{s.HallId}/blocks",
            new StringContent(blocks, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

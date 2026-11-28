using System.Text.Json;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Tests.Rules;

/// <summary>
/// Runs the shared JSON test vectors (tests/vectors/rules) against the C# engine. The same files are meant
/// to be run by the TypeScript fake engine, so the two implementations cannot drift apart.
/// </summary>
public class RuleVectorTests
{
    private static string VectorDirectory => Path.Combine(AppContext.BaseDirectory, "vectors", "rules");

    public static TheoryData<string, string> Vectors()
    {
        var data = new TheoryData<string, string>();
        foreach (var file in Directory.GetFiles(VectorDirectory, "*.json").Order(StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var vector in doc.RootElement.GetProperty("vectors").EnumerateArray())
            {
                data.Add(Path.GetFileName(file), vector.GetProperty("name").GetString()!);
            }
        }

        return data;
    }

    [Fact]
    public void Vector_files_exist_and_have_unique_names()
    {
        var all = Vectors().Select(row => $"{row.Data.Item1}/{row.Data.Item2}").ToList();
        Assert.True(all.Count >= 40, $"expected at least 40 vectors, found {all.Count}");
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Vectors))]
    public void Vector(string file, string name)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(VectorDirectory, file)));
        var vector = doc.RootElement.GetProperty("vectors").EnumerateArray()
            .Single(v => v.GetProperty("name").GetString() == name);

        var rules = RuleParser.ParseRuleSet(vector.GetProperty("ruleSet"), "$.ruleSet");
        var state = vector.TryGetProperty("state", out var s) ? SessionStateJson.Parse(s, "$.state") : new SessionState();
        var expect = vector.GetProperty("expect");

        var kind = vector.TryGetProperty("kind", out var k) ? k.GetString() : "handle";
        switch (kind)
        {
            case "handle":
                AssertHandle(rules, state, RuleParser.ParseEvent(vector.GetProperty("event"), "$.event"), expect);
                break;
            case "inspect":
                AssertInspect(rules, state, vector, expect);
                break;
            default:
                Assert.Fail($"Unknown vector kind '{kind}'.");
                break;
        }
    }

    private static void AssertHandle(RuleSet rules, SessionState state, SessionEvent ev, JsonElement expect)
    {
        var before = SessionStateJson.ToJson(state).ToJsonString();
        var result = RulesEngine.Handle(rules, state, ev);

        Assert.Equal(before, SessionStateJson.ToJson(state).ToJsonString()); // the input is never modified

        if (expect.TryGetProperty("fired", out var fired)) Assert.Equal(Strings(fired), result.Fired);
        if (expect.TryGetProperty("blocked", out var blocked)) Assert.Equal(Strings(blocked), result.Blocked);
        if (expect.TryGetProperty("warnings", out var warnings)) Assert.Equal(warnings.GetInt32(), result.Warnings.Count);

        if (expect.TryGetProperty("values", out var values))
        {
            foreach (var p in values.EnumerateObject())
            {
                Assert.True(result.State.Values.TryGetValue(p.Name, out var actual), $"state value '{p.Name}' is not set");
                Assert.True(JsonEquals(p.Value, actual), $"state value '{p.Name}': expected {p.Value.GetRawText()}, was {actual.GetRawText()}");
            }
        }

        if (expect.TryGetProperty("holdings", out var holdings))
        {
            foreach (var holder in holdings.EnumerateObject())
            {
                foreach (var item in holder.Value.EnumerateObject())
                {
                    Assert.Equal(item.Value.GetInt32(), result.State.CountOf(holder.Name, item.Name));
                }
            }
        }

        AssertMap(expect, "characterScenes", result.State.CharacterScenes);
        AssertMap(expect, "previousScenes", result.State.PreviousScenes);

        if (expect.TryGetProperty("reveals", out var reveals))
        {
            var expected = reveals.EnumerateArray().Select(r => (
                Kind: r.GetProperty("kind").GetString()!,
                Content: r.TryGetProperty("content", out var c) ? c.GetString() : null,
                Seconds: r.TryGetProperty("seconds", out var sec) ? sec.GetInt32() : (int?)null,
                Character: r.TryGetProperty("character", out var ch) ? ch.GetString() : null)).ToList();
            var actual = result.Reveals.Select(r => (
                Kind: KindName(r.Kind), r.Content, r.Seconds, r.Character)).ToList();
            Assert.Equal(expected, actual);
        }
    }

    private static void AssertInspect(RuleSet rules, SessionState state, JsonElement vector, JsonElement expect)
    {
        var character = vector.TryGetProperty("character", out var c) ? c.GetString() : null;
        var now = DateTimeOffset.Parse(vector.GetProperty("now").GetString()!);
        var inspections = RulesEngine.Inspect(rules, state, character, now).ToDictionary(i => i.InteractionId);

        foreach (var expected in expect.GetProperty("interactions").EnumerateObject())
        {
            var inspection = Assert.Contains(expected.Name, inspections);
            Assert.Equal(expected.Value.GetProperty("passed").GetBoolean(), inspection.Explanation.Passed);
            Assert.Equal(
                Strings(expected.Value.GetProperty("failed")),
                inspection.Explanation.FailedLeaves().Select(f => f.Kind));
        }
    }

    private static void AssertMap(JsonElement expect, string name, Dictionary<string, string> actual)
    {
        if (!expect.TryGetProperty(name, out var map)) return;
        foreach (var p in map.EnumerateObject())
        {
            Assert.True(actual.TryGetValue(p.Name, out var value), $"{name}['{p.Name}'] is not set");
            Assert.Equal(p.Value.GetString(), value);
        }
    }

    private static string[] Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToArray();

    private static string KindName(RevealKind kind) => kind switch
    {
        RevealKind.FreeText => "freeText",
        RevealKind.Qr => "qr",
        _ => kind.ToString().ToLowerInvariant(),
    };

    private static bool JsonEquals(JsonElement a, JsonElement b) =>
        (a.ValueKind, b.ValueKind) switch
        {
            (JsonValueKind.Number, JsonValueKind.Number) => a.GetDecimal() == b.GetDecimal(),
            (JsonValueKind.String, JsonValueKind.String) => a.GetString() == b.GetString(),
            _ => a.ValueKind == b.ValueKind && a.GetRawText() == b.GetRawText(),
        };
}

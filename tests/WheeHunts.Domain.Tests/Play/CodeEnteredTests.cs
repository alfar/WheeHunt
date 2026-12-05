using WheeHunts.Domain.Play;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// A code typed into a code-word block is an event rules can listen for, right or wrong. It runs before the
/// "puzzle solved" rules, so both can react to the same attempt.
/// </summary>
public class CodeEnteredTests
{
    private static (Session Session, Device Device) Started(string interactions)
    {
        var f = new PlayFixtures();
        f.Blueprint.SetRules(J($$"""{ "interactions": [ {{interactions}} ] }"""), T0);
        var session = f.StartSession();
        var device = session.Join("p", T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);
        return (session, device);
    }

    private static string[] Journal(Session session, Device device) =>
        session.View(device, T0).Journal.Select(j => j.Content ?? "").ToArray();

    [Fact]
    public void A_particular_wrong_code_can_be_answered_by_a_rule()
    {
        var (session, device) = Started("""
            { "id": "close", "on": { "type": "codeEntered", "puzzle": "gate", "code": "juleaften" },
              "effects": [ { "type": "reveal", "kind": "text", "content": "Almost - think of a bird" } ] }
            """);

        var outcome = session.Attempt(device, "gate", Text("  JuleAften "), T0);

        Assert.Equal(AttemptStatus.Wrong, outcome.Status);
        Assert.Equal(["Almost - think of a bird"], Journal(session, device));
    }

    [Fact]
    public void A_wrong_code_no_rule_listens_for_changes_nothing()
    {
        var (session, device) = Started("""
            { "id": "close", "on": { "type": "codeEntered", "puzzle": "gate", "code": "juleaften" },
              "effects": [ { "type": "reveal", "kind": "text", "content": "Almost" } ] }
            """);
        var version = session.Version;

        session.Attempt(device, "gate", Text("something else"), T0);

        Assert.Equal(version, session.Version);
        Assert.Empty(Journal(session, device));
    }

    [Fact]
    public void A_rule_with_no_code_hears_every_code_for_that_puzzle_and_counts_them()
    {
        var (session, device) = Started("""
            { "id": "count", "on": { "type": "codeEntered", "puzzle": "gate" },
              "effects": [ { "type": "changeState", "ref": { "scope": "hunt", "name": "tries" }, "by": 1 } ] }
            """);

        session.Attempt(device, "gate", Text("a"), T0);
        session.Attempt(device, "gate", Text("b"), T0);

        Assert.Contains("\"hunt/tries\":2", session.StateJson);
    }

    [Fact]
    public void A_right_code_runs_the_code_rules_and_then_the_solved_rules_which_see_the_puzzle_as_solved()
    {
        var (session, device) = Started("""
            { "id": "heard", "on": { "type": "codeEntered", "puzzle": "gate" },
              "when": { "type": "state", "ref": { "scope": "puzzle", "id": "gate", "name": "solved" }, "value": true },
              "effects": [ { "type": "reveal", "kind": "text", "content": "heard it solved" } ] },
            { "id": "solved", "on": { "type": "puzzleSolved", "puzzle": "gate" },
              "effects": [ { "type": "reveal", "kind": "text", "content": "solved" } ] }
            """);

        session.Attempt(device, "gate", Text("JULEAND"), T0);

        Assert.Equal(["heard it solved", "solved"], Journal(session, device));
    }

    [Fact]
    public void A_code_for_another_puzzle_is_not_heard()
    {
        var (session, device) = Started("""
            { "id": "other", "on": { "type": "codeEntered", "puzzle": "somewhere-else" },
              "effects": [ { "type": "reveal", "kind": "text", "content": "no" } ] }
            """);

        session.Attempt(device, "gate", Text("JULEAND"), T0);

        Assert.Empty(Journal(session, device));
    }

    [Fact]
    public void A_puzzle_that_is_already_solved_does_not_run_code_rules_again()
    {
        var (session, device) = Started("""
            { "id": "heard", "on": { "type": "codeEntered", "puzzle": "gate" },
              "effects": [ { "type": "reveal", "kind": "text", "content": "heard" } ] }
            """);
        session.Attempt(device, "gate", Text("JULEAND"), T0);

        session.Attempt(device, "gate", Text("JULEAND"), T0.AddMinutes(1));

        Assert.Equal(["heard"], Journal(session, device));
    }
}

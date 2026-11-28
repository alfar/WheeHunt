using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Play;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>A small playable Blueprint used by the Hunt and Session tests.</summary>
internal sealed class PlayFixtures
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    public static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public Blueprint Blueprint { get; }

    public Scene Hall { get; }

    public Scene Box { get; }

    public PlayFixtures(bool twoCharacters = false)
    {
        Blueprint = Blueprint.Create(Owner, "Julejagt", null, "da", T0);
        Hall = Blueprint.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);
        Box = Blueprint.AddScene("Kassen", null, SceneMedium.Virtual, null, T0);

        Blueprint.SetSceneBlocks(Hall.Id, J("""
            [
              { "id": "intro", "type": "text", "config": { "text": "Welcome", "style": "heading" } },
              { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND", "prompt": "Which word?" } },
              { "id": "secret", "type": "text", "config": { "text": "Hidden until the gate opens" },
                "visibleWhen": { "type": "state", "ref": { "scope": "hunt", "name": "open" }, "value": true } }
            ]
            """), T0);
        Blueprint.SetSceneBlocks(Box.Id, J("""[ { "id": "box-text", "type": "text", "config": { "text": "A box" } } ]"""), T0);

        Blueprint.SetRules(J($$"""
            { "interactions": [
              { "id": "solve", "on": { "type": "puzzleSolved", "puzzle": "gate" },
                "effects": [
                  { "type": "setState", "ref": { "scope": "hunt", "name": "open" }, "value": true },
                  { "type": "reveal", "kind": "text", "content": "Door opens" },
                  { "type": "createItem", "item": "key" } ] },
              { "id": "enter-box", "on": { "type": "sceneOpened", "scene": "{{Box.Id}}" },
                "effects": [ { "type": "reveal", "kind": "letter", "content": "K" } ] },
              { "id": "psst", "on": { "type": "sceneOpened", "scene": "{{Hall.Id}}" },
                "effects": [ { "type": "reveal", "kind": "text", "content": "Psst", "character": "thief" } ] },
              { "id": "use-key", "on": { "type": "itemUsed", "item": "key", "on": { "scene": "{{Hall.Id}}" } },
                "effects": [
                  { "type": "consumeItem", "item": "key" },
                  { "type": "reveal", "kind": "text", "content": "Click" } ] }
            ] }
            """), T0);

        if (twoCharacters)
        {
            Blueprint.SetCharacters(J("""
                [ { "id": "thief", "name": "Tyven", "attributes": { "role": "thief" } },
                  { "id": "priest", "name": "Præsten" } ]
                """), T0);
        }
    }

    public Session StartSession(string code = "ABC234") => Session.Start(Guid.NewGuid(), Blueprint, code, T0);

    public static JsonElement J(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    public static JsonElement Text(string value) => JsonSerializer.SerializeToElement(value);
}

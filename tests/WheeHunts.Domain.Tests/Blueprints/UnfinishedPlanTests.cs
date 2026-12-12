using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Hunts;
using WheeHunts.Domain.Play;
using WheeHunts.Domain.Tests.Play;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>
/// A plan may be saved unfinished (an empty image, a code word with no answer). A blueprint never complains about it;
/// a hunt lists what is still to do, and cannot be played until the list is empty.
/// </summary>
public class UnfinishedPlanTests
{
    private const string EmptyImage = """{ "id": "photo", "type": "image", "config": { "image": { "kind": "none" }, "alt": "Where the key is hidden" } }""";
    private const string EmptyCode = """{ "id": "gate", "type": "code-word", "config": { "answer": "" } }""";
    private const string Picker = """{ "id": "pick", "type": "character-picker", "config": {} }""";

    private static (Hunt Hunt, Scene Scene) HuntWith(string blocks)
    {
        var hunt = Hunt.Create(Owner, "Jagt", null, "da", T0);
        var scene = hunt.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);
        hunt.SetSceneBlocks(scene.Id, JsonDocument.Parse(blocks).RootElement.Clone(), T0);
        return (hunt, scene);
    }

    [Fact]
    public void A_hunt_with_an_empty_image_saves_and_lists_it_as_to_do()
    {
        var (hunt, scene) = HuntWith($"[ {EmptyImage} ]");

        var issue = Assert.Single(PlanValidator.Validate(hunt));

        Assert.Equal(("hunt.field.missing", "photo"), (issue.Code, issue.Subject));
        Assert.Equal(scene.Id.ToString(), issue.Parameters!["scene"]);
        Assert.Equal("image", issue.Parameters["field"]);
        Assert.True(PlanValidator.IsUnfinished(hunt));
    }

    [Fact]
    public void A_blueprint_may_leave_the_same_fields_empty_without_a_word()
    {
        var blueprint = Blueprint.Create(Owner, "Dele", null, "da", T0);
        var scene = blueprint.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);
        blueprint.SetSceneBlocks(scene.Id, J($"[ {EmptyImage}, {EmptyCode} ]"), T0);

        Assert.Empty(PlanValidator.Validate(blueprint));
        Assert.False(PlanValidator.IsUnfinished(blueprint));
    }

    private const string EmptyTexts = """
        [ { "id": "pic", "type": "image", "config": { "image": { "kind": "url", "url": "https://e.test/a.png" }, "alt": "" } },
          { "id": "words", "type": "text", "config": { "text": "" } },
          { "id": "card", "type": "hint-card", "config": { "text": "", "image": { "kind": "url", "url": "https://e.test/a.png" }, "imageAlt": "" } } ]
        """;

    [Fact]
    public void A_blueprint_saves_empty_descriptions_and_texts_without_a_word()
    {
        var blueprint = Blueprint.Create(Owner, "Dele", null, "da", T0);
        var scene = blueprint.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);

        blueprint.SetSceneBlocks(scene.Id, J(EmptyTexts), T0);

        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Fact]
    public void A_hunt_saves_empty_descriptions_and_texts_and_lists_each_as_to_do()
    {
        var (hunt, _) = HuntWith(EmptyTexts);

        var issues = PlanValidator.Validate(hunt).Where(i => i.Code == "hunt.field.missing").ToList();

        Assert.Equal(["pic", "words", "card", "card"], issues.Select(i => i.Subject));
        Assert.Equal(["alt", "text", "text", "imageAlt"], issues.Select(i => i.Parameters!["field"]));
    }

    [Fact]
    public void Empty_fields_inside_containers_are_found_too_and_each_one_is_listed()
    {
        var (hunt, _) = HuntWith($$"""
            [ { "id": "wrap", "type": "box", "config": {}, "children": { "default": [ {{EmptyImage}} ] } },
              {{EmptyCode}},
              { "id": "hint", "type": "hint-card", "config": { "text": "x", "image": { "kind": "none" }, "imageAlt": "y" } },
              { "id": "blink", "type": "morse-lamp", "config": { "message": "" } } ]
            """);

        var issues = PlanValidator.Validate(hunt).Where(i => i.Code == "hunt.field.missing").ToList();

        Assert.Equal(["photo", "gate", "hint", "blink"], issues.Select(i => i.Subject));
        Assert.Equal(["image", "answer", "image", "message"], issues.Select(i => i.Parameters!["field"]));
    }

    [Fact]
    public void A_filled_in_hunt_has_nothing_to_do()
    {
        var (hunt, _) = HuntWith("""
            [ { "id": "photo", "type": "image", "config": { "image": { "kind": "url", "url": "https://e.test/a.png" }, "alt": "x" } },
              { "id": "gate", "type": "code-word", "config": { "answer": "JULEAND" } },
              { "id": "hint", "type": "hint-card", "config": { "text": "x" } } ]
            """);

        Assert.Empty(PlanValidator.Validate(hunt));
        Assert.False(PlanValidator.IsUnfinished(hunt));
    }

    [Fact]
    public void A_code_word_made_only_of_spaces_has_no_answer()
    {
        var (hunt, _) = HuntWith("""[ { "id": "gate", "type": "code-word", "config": { "answer": "  " } } ]""");

        Assert.True(PlanValidator.IsUnfinished(hunt));
    }

    [Fact]
    public void A_code_word_with_no_answer_can_never_be_solved_even_by_typing_spaces()
    {
        var f = new PlayFixtures();
        f.Blueprint.SetSceneBlocks(f.Hall.Id, J($"[ {EmptyCode} ]"), T0);
        var session = f.StartSession();
        var device = session.Join(DeviceTokens.Hash(DeviceTokens.Generate()), T0);
        session.OpenScene(device, f.Hall.Id.ToString(), T0);

        var result = session.Attempt(device, "gate", JsonDocument.Parse("\"   \"").RootElement.Clone(), T0);

        Assert.NotEqual(Domain.Puzzles.AttemptStatus.Solved, result.Status);
    }

    [Fact]
    public void With_several_roles_to_choose_from_the_start_scene_needs_a_role_picker()
    {
        var (hunt, scene) = HuntWith("""[ { "id": "intro", "type": "text", "config": { "text": "Hi" } } ]""");
        hunt.SetCharacters(J("""[ { "id": "mum", "name": "Mum" }, { "id": "kid", "name": "Kid" } ]"""), T0);

        var issue = Assert.Single(PlanValidator.Validate(hunt));
        Assert.Equal(("hunt.start.no-role-picker", scene.Id.ToString()), (issue.Code, issue.Subject));
        Assert.True(PlanValidator.IsUnfinished(hunt));

        hunt.SetSceneBlocks(scene.Id, J($"[ {Picker} ]"), T0);
        Assert.Empty(PlanValidator.Validate(hunt));
    }

    [Fact]
    public void One_role_or_none_needs_no_picker_and_a_blueprint_never_asks_for_one()
    {
        var (hunt, _) = HuntWith("""[ { "id": "intro", "type": "text", "config": { "text": "Hi" } } ]""");
        Assert.Empty(PlanValidator.Validate(hunt));

        hunt.SetCharacters(J("""[ { "id": "mum", "name": "Mum" } ]"""), T0);
        Assert.Empty(PlanValidator.Validate(hunt));

        var blueprint = Blueprint.Create(Owner, "Dele", null, null, T0);
        blueprint.AddScene("S", null, SceneMedium.Virtual, null, T0);
        blueprint.SetCharacters(J("""[ { "id": "mum", "name": "Mum" }, { "id": "kid", "name": "Kid" } ]"""), T0);
        Assert.Empty(PlanValidator.Validate(blueprint));
    }

    [Fact]
    public void Roles_that_start_in_a_scene_are_not_chosen_at_the_start_so_they_need_no_picker()
    {
        var (hunt, scene) = HuntWith("""[ { "id": "intro", "type": "text", "config": { "text": "Hi" } } ]""");
        hunt.SetCharacters(J($$"""[ { "id": "mum", "name": "Mum", "startScene": "{{scene.Id}}" }, { "id": "kid", "name": "Kid", "startScene": "{{scene.Id}}" } ]"""), T0);

        Assert.Empty(PlanValidator.Validate(hunt));
    }
}

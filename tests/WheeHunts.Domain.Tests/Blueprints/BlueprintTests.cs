using WheeHunts.Domain;
using WheeHunts.Domain.Blueprints;

namespace WheeHunts.Domain.Tests.Blueprints;

public class BlueprintTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T1 = T0.AddMinutes(5);
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static Blueprint NewBlueprint() => Blueprint.Create(Owner, "Julejagt", null, "da", T0);

    private static void AssertCode(string code, Action act) =>
        Assert.Equal(code, Assert.Throws<DomainException>(act).Code);

    // --- Creating ---

    [Fact]
    public void Create_trims_title_and_sets_owner_and_timestamps()
    {
        var blueprint = Blueprint.Create(Owner, "  Julejagt  ", "  En jagt  ", " da ", T0);

        Assert.NotEqual(Guid.Empty, blueprint.Id);
        Assert.Equal(Owner, blueprint.OwnerId);
        Assert.Equal("Julejagt", blueprint.Title);
        Assert.Equal("En jagt", blueprint.Description);
        Assert.Equal("da", blueprint.Language);
        Assert.Equal(T0, blueprint.CreatedAt);
        Assert.Equal(T0, blueprint.UpdatedAt);
        Assert.Null(blueprint.StartSceneId);
        Assert.Empty(blueprint.Scenes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_requires_a_title(string? title) =>
        AssertCode("blueprint.title.required", () => Blueprint.Create(Owner, title!, null, null, T0));

    [Fact]
    public void Create_rejects_overlong_title() =>
        AssertCode(
            "blueprint.title.too-long",
            () => Blueprint.Create(Owner, new string('x', Blueprint.MaxTitleLength + 1), null, null, T0));

    [Fact]
    public void Create_requires_an_owner() =>
        AssertCode("blueprint.owner.required", () => Blueprint.Create(Guid.Empty, "x", null, null, T0));

    [Fact]
    public void Blank_optional_fields_become_null()
    {
        var blueprint = Blueprint.Create(Owner, "x", "   ", "", T0);

        Assert.Null(blueprint.Description);
        Assert.Null(blueprint.Language);
    }

    [Fact]
    public void UpdateDetails_changes_fields_and_touches_timestamp()
    {
        var blueprint = NewBlueprint();

        blueprint.UpdateDetails("Nyt navn", "Ny tekst", "en", T1);

        Assert.Equal("Nyt navn", blueprint.Title);
        Assert.Equal("Ny tekst", blueprint.Description);
        Assert.Equal("en", blueprint.Language);
        Assert.Equal(T0, blueprint.CreatedAt);
        Assert.Equal(T1, blueprint.UpdatedAt);
    }

    // --- Scenes ---

    [Fact]
    public void First_scene_becomes_the_start_scene_and_later_ones_do_not()
    {
        var blueprint = NewBlueprint();

        var first = blueprint.AddScene("Hallen", null, SceneMedium.Virtual, null, T1);
        var second = blueprint.AddScene("Klaveret", null, SceneMedium.Physical, "Stuen", T1);

        Assert.Equal(first.Id, blueprint.StartSceneId);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, blueprint.Scenes.Count);
        Assert.Equal(T1, blueprint.UpdatedAt);
    }

    [Fact]
    public void AddScene_validates_title_and_medium()
    {
        var blueprint = NewBlueprint();

        AssertCode("scene.title.required", () => blueprint.AddScene(" ", null, SceneMedium.Virtual, null, T1));
        AssertCode("scene.medium.invalid", () => blueprint.AddScene("x", null, (SceneMedium)99, null, T1));
        Assert.Empty(blueprint.Scenes);
    }

    [Fact]
    public void UpdateScene_changes_the_scene_and_rejects_unknown_ids()
    {
        var blueprint = NewBlueprint();
        var scene = blueprint.AddScene("Hallen", null, SceneMedium.Virtual, null, T0);

        blueprint.UpdateScene(scene.Id, "Gangen", "Mørkt", SceneMedium.Hybrid, "Ved døren", T1);

        Assert.Equal("Gangen", scene.Title);
        Assert.Equal("Mørkt", scene.Description);
        Assert.Equal(SceneMedium.Hybrid, scene.Medium);
        Assert.Equal("Ved døren", scene.Place);
        AssertCode(
            "scene.not-found",
            () => blueprint.UpdateScene(Guid.NewGuid(), "x", null, SceneMedium.Virtual, null, T1));
    }

    [Fact]
    public void SetStartScene_requires_a_scene_in_this_blueprint()
    {
        var blueprint = NewBlueprint();
        blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = blueprint.AddScene("B", null, SceneMedium.Virtual, null, T0);

        blueprint.SetStartScene(b.Id, T1);

        Assert.Equal(b.Id, blueprint.StartSceneId);
        AssertCode("scene.not-found", () => blueprint.SetStartScene(Guid.NewGuid(), T1));
    }

    [Fact]
    public void RemoveScene_also_removes_its_connections_and_moves_the_start_scene()
    {
        var blueprint = NewBlueprint();
        var a = blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = blueprint.AddScene("B", null, SceneMedium.Virtual, null, T0);
        var c = blueprint.AddScene("C", null, SceneMedium.Virtual, null, T0);
        blueprint.Connect(a.Id, b.Id, false, T0);
        blueprint.Connect(b.Id, c.Id, false, T0);

        blueprint.RemoveScene(a.Id, T1);

        Assert.Equal(2, blueprint.Scenes.Count);
        var remaining = Assert.Single(blueprint.Connections);
        Assert.Equal(b.Id, remaining.FromSceneId);
        Assert.Equal(b.Id, blueprint.StartSceneId);
    }

    [Fact]
    public void Removing_the_last_scene_clears_the_start_scene()
    {
        var blueprint = NewBlueprint();
        var only = blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);

        blueprint.RemoveScene(only.Id, T1);

        Assert.Null(blueprint.StartSceneId);
    }

    // --- Connections ---

    [Fact]
    public void Connect_creates_a_directed_connection()
    {
        var blueprint = NewBlueprint();
        var a = blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = blueprint.AddScene("B", null, SceneMedium.Physical, null, T0);

        var connection = blueprint.Connect(a.Id, b.Id, true, T1);

        Assert.Equal(a.Id, connection.FromSceneId);
        Assert.Equal(b.Id, connection.ToSceneId);
        Assert.True(connection.Enforced);
        // The reverse direction is a different connection and is allowed.
        blueprint.Connect(b.Id, a.Id, false, T1);
        Assert.Equal(2, blueprint.Connections.Count);
    }

    [Fact]
    public void Connect_rejects_self_duplicates_and_unknown_scenes()
    {
        var blueprint = NewBlueprint();
        var a = blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = blueprint.AddScene("B", null, SceneMedium.Virtual, null, T0);
        blueprint.Connect(a.Id, b.Id, false, T0);

        AssertCode("connection.self", () => blueprint.Connect(a.Id, a.Id, false, T1));
        AssertCode("connection.duplicate", () => blueprint.Connect(a.Id, b.Id, true, T1));
        AssertCode("scene.not-found", () => blueprint.Connect(a.Id, Guid.NewGuid(), false, T1));
        AssertCode("scene.not-found", () => blueprint.Connect(Guid.NewGuid(), b.Id, false, T1));
        Assert.Single(blueprint.Connections);
    }

    [Fact]
    public void SetConnectionEnforced_and_Disconnect_work_and_reject_unknown_ids()
    {
        var blueprint = NewBlueprint();
        var a = blueprint.AddScene("A", null, SceneMedium.Virtual, null, T0);
        var b = blueprint.AddScene("B", null, SceneMedium.Virtual, null, T0);
        var connection = blueprint.Connect(a.Id, b.Id, false, T0);

        blueprint.SetConnectionEnforced(connection.Id, true, T1);
        Assert.True(connection.Enforced);

        blueprint.Disconnect(connection.Id, T1);
        Assert.Empty(blueprint.Connections);
        AssertCode("connection.not-found", () => blueprint.Disconnect(connection.Id, T1));
        AssertCode("connection.not-found", () => blueprint.SetConnectionEnforced(Guid.NewGuid(), true, T1));
    }
}

using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>The catalogue formats, the loader's validation and copying a recipe into a Scene.</summary>
public class CatalogueTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Owner = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static string CatalogueDirectory => Path.Combine(AppContext.BaseDirectory, "catalogue");

    private static IEnumerable<CatalogueDocument> Files(string folder) =>
        Directory.GetFiles(Path.Combine(CatalogueDirectory, folder), "*.json").Order(StringComparer.Ordinal)
            .Select(f => new CatalogueDocument(Path.GetFileName(f), File.ReadAllText(f)));

    private static MaterialCatalogue Shipped() => CatalogueParser.Parse(Files("materials"), Files("recipes"));

    // --- the shipped catalogue ------------------------------------------------------------------------------

    [Fact]
    public void The_shipped_catalogue_is_valid_and_has_at_least_ten_recipes()
    {
        var catalogue = Shipped();

        Assert.True(catalogue.Recipes.Count >= 10, $"expected at least 10 recipes, found {catalogue.Recipes.Count}");
        Assert.NotEmpty(catalogue.Materials);
    }

    [Fact]
    public void Every_shipped_recipe_is_in_both_languages_and_covers_setup_run_book_and_reset()
    {
        foreach (var recipe in Shipped().Recipes)
        {
            Assert.Contains("en", recipe.Content.Keys);
            Assert.Contains("en", recipe.Name.Languages);
            Assert.Contains("en", recipe.Summary.Languages);
            var sections = recipe.ContentFor("da").Select(b => b.Section).ToHashSet();
            Assert.True(sections.SetEquals(SetupSections.All), $"{recipe.Id} should have setup, runbook and reset blocks.");
        }
    }

    [Fact]
    public void Every_shipped_material_has_an_english_name()
    {
        foreach (var material in Shipped().Materials)
        {
            Assert.Contains("en", material.Name.Languages);
        }
    }

    [Fact]
    public void Every_shipped_recipe_can_be_added_to_a_scene_in_either_language()
    {
        foreach (var recipe in Shipped().Recipes)
        {
            foreach (var language in new[] { "da", "en" })
            {
                var (bp, scene) = BlueprintWithScene();
                bp.AddRecipeToScene(scene.Id, recipe, language, T0);
                Assert.Equal(recipe.ContentFor(language).Count, scene.SetupBlocks.Count);
            }
        }
    }

    // --- failure paths in the files -------------------------------------------------------------------------

    private const string Materials = """
        [ { "id": "lock", "kind": "material", "name": { "da": "Lås", "en": "Lock" }, "tags": ["padlock"], "affordances": ["holds-code"] },
          { "id": "drill", "kind": "tool", "name": { "da": "Bor" } } ]
        """;

    private static string Recipe(string id = "box", string extra = "", string? content = null) => $$"""
        { "id": "{{id}}", "name": { "da": "Kasse" }, "summary": { "da": "En kasse" },
          "materials": [ { "id": "lock" } ], "tools": ["drill"], {{extra}}
          "content": {{content ?? """{ "da": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ] }"""}} }
        """;

    private static CatalogueException Rejected(string materials, params (string File, string Json)[] recipes) =>
        Assert.Throws<CatalogueException>(() => CatalogueParser.Parse(
            [new CatalogueDocument("materials.json", materials)],
            recipes.Select(r => new CatalogueDocument(r.File, r.Json))));

    [Fact]
    public void A_minimal_catalogue_parses()
    {
        var catalogue = CatalogueParser.Parse(
            [new CatalogueDocument("materials.json", Materials)], [new CatalogueDocument("box.json", Recipe())]);

        var recipe = Assert.IsType<Recipe>(catalogue.FindRecipe("box"));
        Assert.Equal("none", recipe.Yields);
        Assert.Equal(1, recipe.Materials.Single().Quantity);
        Assert.False(recipe.Reusable);
        Assert.Null(catalogue.FindRecipe("missing"));
        Assert.Equal(MaterialKind.Tool, catalogue.FindMaterial("drill")!.Kind);
    }

    [Theory]
    [InlineData("""[ { "id": "lock", "kind": "gadget", "name": { "da": "x" } } ]""", "$[0].kind")]
    [InlineData("""[ { "id": "Lock", "kind": "material", "name": { "da": "x" } } ]""", "$[0].id")]
    [InlineData("""[ { "id": "lock", "kind": "material", "name": { "en": "x" } } ]""", "$[0].name.da")]
    [InlineData("""[ { "id": "lock", "kind": "material", "name": { "da": "x", "de": "y" } } ]""", "$[0].name.de")]
    [InlineData("""[ { "id": "lock", "kind": "material", "name": { "da": "x" }, "colour": "red" } ]""", "$[0].colour")]
    [InlineData("""[ { "id": "lock", "kind": "material", "name": { "da": "x" }, "tags": ["a", "a"] } ]""", "$[0].tags[1]")]
    [InlineData("""{ "id": "lock" }""", "$")]
    [InlineData("not json", "$")]
    public void Invalid_materials_are_rejected_with_the_file_and_the_path(string json, string path)
    {
        var e = Rejected(json);

        Assert.Equal("materials.json", e.File);
        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void A_material_id_may_not_be_used_twice()
    {
        var e = Rejected("""
            [ { "id": "lock", "kind": "material", "name": { "da": "a" } },
              { "id": "lock", "kind": "tool", "name": { "da": "b" } } ]
            """);

        Assert.Contains("used twice", e.Message);
    }

    [Theory]
    [InlineData("\"materials\": [ { \"id\": \"nothing\" } ],", "$.materials[0].id")]
    [InlineData("\"materials\": [ { \"id\": \"drill\" } ],", "$.materials[0].id")]       // a tool is not a material
    [InlineData("\"materials\": [ { \"id\": \"lock\" }, { \"id\": \"lock\" } ],", "$.materials[1].id")]
    [InlineData("\"materials\": [ { \"id\": \"lock\", \"quantity\": 0 } ],", "$.materials[0].quantity")]
    [InlineData("\"materials\": [ { \"id\": \"lock\", \"optional\": \"yes\" } ],", "$.materials[0].optional")]
    [InlineData("\"tools\": [ \"lock\" ],", "$.tools[0]")]                                // a material is not a tool
    [InlineData("\"tools\": [ \"drill\", \"drill\" ],", "$.tools[1]")]
    [InlineData("\"yields\": \"treasure\",", "$.yields")]
    [InlineData("\"ageMin\": 12, \"ageMax\": 6,", "$.ageMax")]
    [InlineData("\"prepMinutes\": 100000,", "$.prepMinutes")]
    [InlineData("\"reusable\": 1,", "$.reusable")]
    [InlineData("\"colour\": \"red\",", "$.colour")]
    public void Invalid_recipes_are_rejected_with_the_file_and_the_path(string extra, string path)
    {
        // Built without the defaults of Recipe(), so each case controls exactly the property under test.
        var json = $$"""
            { "id": "box", "name": { "da": "Kasse" }, "summary": { "da": "En kasse" }, {{extra}}
              "content": { "da": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ] } }
            """;

        var e = Rejected(Materials, ("box.json", json));

        Assert.Equal("box.json", e.File);
        Assert.Equal(path, e.Path);
    }

    [Theory]
    [InlineData("""{ "en": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ] }""", "$.content.da")]
    [InlineData("""{ "da": [] }""", "$.content.da")]
    [InlineData("""{ "da": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ], "de": [] }""", "$.content.de")]
    [InlineData("""{ "da": [ { "id": "a", "section": "setup", "type": "code-word", "config": { "answer": "x" } } ] }""", "$.content.da[0].type")]
    [InlineData("""{ "da": [ { "id": "a", "section": "nope", "type": "text", "config": { "text": "x" } } ] }""", "$.content.da[0].section")]
    // Every language must have the same blocks as Danish, or inserting would depend on the language.
    [InlineData("""{ "da": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ], "en": [ { "id": "b", "section": "setup", "type": "text", "config": { "text": "x" } } ] }""", "$.content.en")]
    [InlineData("""{ "da": [ { "id": "a", "section": "setup", "type": "text", "config": { "text": "x" } } ], "en": [ { "id": "a", "section": "reset", "type": "text", "config": { "text": "x" } } ] }""", "$.content.en")]
    public void Invalid_recipe_content_is_rejected_with_the_path(string content, string path)
    {
        var e = Rejected(Materials, ("box.json", Recipe(content: content)));

        Assert.Equal(path, e.Path);
    }

    [Fact]
    public void A_recipe_file_must_be_named_after_the_recipe()
    {
        var e = Rejected(Materials, ("other.json", Recipe()));

        Assert.Equal("$.id", e.Path);
    }

    [Fact]
    public void A_recipe_id_may_not_be_used_twice()
    {
        // Two files cannot both be named after the same id, so a clash needs the same file name in two folders.
        var e = Rejected(Materials, ("box.json", Recipe()), ("box.json", Recipe()));

        Assert.Contains("used twice", e.Message);
    }

    [Fact]
    public void A_recipe_file_that_is_not_json_is_rejected()
    {
        var e = Rejected(Materials, ("box.json", "{ nope"));

        Assert.Equal("box.json", e.File);
    }

    // --- localisation ---------------------------------------------------------------------------------------

    [Fact]
    public void A_missing_translation_falls_back_to_danish()
    {
        var recipe = CatalogueParser.Parse(
            [new CatalogueDocument("materials.json", Materials)], [new CatalogueDocument("box.json", Recipe())]).FindRecipe("box")!;

        Assert.Equal("Kasse", recipe.Name.Get("en"));
        Assert.Equal("Kasse", recipe.Name.Get(null));
        Assert.Equal("Kasse", recipe.Name.Get("da"));
        Assert.Equal("x", recipe.ContentFor("en").Single().Config.GetProperty("text").GetString());
    }

    // --- copying a recipe into a scene ----------------------------------------------------------------------

    private static (Blueprint, Scene) BlueprintWithScene()
    {
        var bp = Blueprint.Create(Owner, "Plan", null, "da", T0);
        return (bp, bp.AddScene("Kassen", null, SceneMedium.Physical, null, T0));
    }

    private static Recipe PadlockedBox() => Shipped().FindRecipe("padlocked-box")!;

    [Fact]
    public void Adding_a_recipe_copies_its_blocks_into_the_scene_with_their_sections()
    {
        var (bp, scene) = BlueprintWithScene();

        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0.AddMinutes(5));

        Assert.Equal(PadlockedBox().ContentFor("en").Count, scene.SetupBlocks.Count);
        Assert.All(scene.SetupBlocks, b => Assert.StartsWith("padlocked-box-", b.Id));
        Assert.Contains(scene.SetupBlocks, b => b.Section == SetupSections.Runbook);
        Assert.Contains("Put the treasure", scene.SetupBlocksJson);
        Assert.Equal(T0.AddMinutes(5), bp.UpdatedAt);
        Assert.Empty(scene.Blocks); // nothing reaches the player layout
    }

    [Fact]
    public void The_language_decides_the_text_and_an_unknown_one_gets_danish()
    {
        var (bp, scene) = BlueprintWithScene();

        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "da", T0);
        Assert.StartsWith("Læg skatten", scene.SetupBlocks[0].Config.GetProperty("text").GetString());

        var (bp2, scene2) = BlueprintWithScene();
        bp2.AddRecipeToScene(scene2.Id, PadlockedBox(), "fr", T0);
        Assert.StartsWith("Læg skatten", scene2.SetupBlocks[0].Config.GetProperty("text").GetString());
    }

    [Fact]
    public void The_same_recipe_can_be_added_twice_and_the_ids_stay_unique()
    {
        var (bp, scene) = BlueprintWithScene();

        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0);
        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0);

        var ids = scene.SetupBlocks.Select(b => b.Id).ToList();
        Assert.Equal(PadlockedBox().ContentFor("en").Count * 2, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void A_recipe_is_added_after_the_blocks_already_there()
    {
        var (bp, scene) = BlueprintWithScene();
        bp.SetSceneSetupBlocks(scene.Id, JsonDocument.Parse("""[ { "id": "mine", "section": "setup", "type": "text", "config": { "text": "My note" } } ]""").RootElement, T0);

        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0);

        Assert.Equal("mine", scene.SetupBlocks[0].Id);
        Assert.True(scene.SetupBlocks.Count > 1);
    }

    [Fact]
    public void The_copy_belongs_to_the_scene_and_can_be_edited_without_touching_the_catalogue()
    {
        var (bp, scene) = BlueprintWithScene();
        bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0);
        var original = PadlockedBox().ContentFor("en").First().Config.GetProperty("text").GetString();

        bp.SetSceneSetupBlocks(
            scene.Id,
            JsonDocument.Parse("""[ { "id": "padlocked-box-build", "section": "setup", "type": "text", "config": { "text": "Edited by the author" } } ]""").RootElement,
            T0);

        Assert.Equal("Edited by the author", scene.SetupBlocks.Single().Config.GetProperty("text").GetString());
        Assert.Equal(original, PadlockedBox().ContentFor("en").First().Config.GetProperty("text").GetString());
    }

    [Fact]
    public void Adding_a_recipe_to_a_full_scene_is_rejected_and_changes_nothing()
    {
        var (bp, scene) = BlueprintWithScene();
        var fill = string.Join(",", Enumerable.Range(0, SetupBlockParser.MaxBlocksPerScene)
            .Select(i => $$"""{ "id": "b{{i}}", "section": "setup", "type": "text", "config": { "text": "x" } }"""));
        bp.SetSceneSetupBlocks(scene.Id, JsonDocument.Parse($"[{fill}]").RootElement, T0);

        var e = Assert.Throws<DomainException>(() => bp.AddRecipeToScene(scene.Id, PadlockedBox(), "en", T0.AddHours(1)));

        Assert.Equal("scene.setup-blocks.too-many", e.Code);
        Assert.Equal(SetupBlockParser.MaxBlocksPerScene, scene.SetupBlocks.Count);
        Assert.Equal(T0, bp.UpdatedAt);
    }

    [Fact]
    public void Adding_a_recipe_to_a_scene_that_is_not_in_the_blueprint_is_not_found()
    {
        var (bp, _) = BlueprintWithScene();

        var e = Assert.Throws<DomainException>(() => bp.AddRecipeToScene(Guid.NewGuid(), PadlockedBox(), "en", T0));

        Assert.Equal("scene.not-found", e.Code);
    }
}

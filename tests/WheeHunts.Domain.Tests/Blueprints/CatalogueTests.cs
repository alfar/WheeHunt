using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>The material catalogue's file format and validation, and what a recipe blueprint says about itself.</summary>
public class CatalogueTests
{
    private static string CatalogueDirectory => Path.Combine(AppContext.BaseDirectory, "catalogue");

    private static IEnumerable<CatalogueDocument> Files(string folder) =>
        Directory.GetFiles(Path.Combine(CatalogueDirectory, folder), "*.json").Order(StringComparer.Ordinal)
            .Select(f => new CatalogueDocument(Path.GetFileName(f), File.ReadAllText(f)));

    private static MaterialCatalogue Shipped() => CatalogueParser.Parse(Files("materials"));

    // --- the shipped catalogue ------------------------------------------------------------------------------

    [Fact]
    public void The_shipped_catalogue_is_valid()
    {
        Assert.NotEmpty(Shipped().Materials);
    }

    [Fact]
    public void Every_shipped_material_has_an_english_name()
    {
        foreach (var material in Shipped().Materials)
        {
            Assert.Contains("en", material.Name.Languages);
        }
    }

    // --- failure paths in the files -------------------------------------------------------------------------

    private const string Materials = """
        [ { "id": "lock", "kind": "material", "name": { "da": "Lås", "en": "Lock" }, "tags": ["padlock"], "affordances": ["holds-code"] },
          { "id": "drill", "kind": "tool", "name": { "da": "Bor" } } ]
        """;

    private static CatalogueException Rejected(string materials) =>
        Assert.Throws<CatalogueException>(() => CatalogueParser.Parse([new CatalogueDocument("materials.json", materials)]));

    [Fact]
    public void A_minimal_catalogue_parses()
    {
        var catalogue = CatalogueParser.Parse([new CatalogueDocument("materials.json", Materials)]);

        Assert.Equal(MaterialKind.Tool, catalogue.FindMaterial("drill")!.Kind);
        Assert.Equal("Lock", catalogue.FindMaterial("lock")!.Name.Get("en"));
        Assert.Null(catalogue.FindMaterial("missing"));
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

    [Fact]
    public void A_missing_translation_falls_back_to_danish()
    {
        var material = CatalogueParser.Parse([new CatalogueDocument("materials.json", Materials)]).FindMaterial("drill")!;

        Assert.Equal("Bor", material.Name.Get("en"));
        Assert.Equal("Bor", material.Name.Get(null));
    }

    // --- recipe information on a blueprint --------------------------------------------------------------------

    [Fact]
    public void A_recipe_document_is_read_into_what_the_recipe_says_about_itself()
    {
        var info = RecipeInfo.FromJson(
            """{"ageMin":8,"ageMax":14,"prepMinutes":25,"materials":[{"id":"paper","quantity":2,"optional":false}],"tools":["printer"],"yields":"code-word","reusable":true}""")!;

        Assert.Equal(8, info.AgeMin);
        Assert.Equal(25, info.PrepMinutes);
        Assert.Equal(new RecipeMaterial("paper", 2, false), info.Materials.Single());
        Assert.Equal(["printer"], info.Tools);
        Assert.Equal("code-word", info.Yields);
        Assert.True(info.Reusable);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    public void No_recipe_document_or_one_that_does_not_parse_means_not_a_recipe(string? json)
    {
        Assert.Null(RecipeInfo.FromJson(json));
    }

    [Fact]
    public void A_new_blueprint_is_private_and_not_a_recipe()
    {
        var blueprint = Blueprint.Create(Guid.NewGuid(), "B", null, null, DateTimeOffset.UtcNow);

        Assert.False(blueprint.IsPublic);
        Assert.Null(blueprint.Recipe);
    }
}

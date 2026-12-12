using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Blueprints;

/// <summary>What a blueprint says about itself (age, preparation, materials) and whether it is public.</summary>
public class BlueprintDetailsTests
{
    private static Blueprint New() => Blueprint.Create(Owner, "Plan", null, "da", T0);

    private static BlueprintDetails Details(
        int? ageMin = 8, int? ageMax = 14, int? prep = 25, bool reusable = true, string? yields = "code-word", params MaterialRequirement[] materials) =>
        new(ageMin, ageMax, prep, reusable, yields, materials);

    [Fact]
    public void A_new_blueprint_is_private_and_says_nothing_about_itself()
    {
        var blueprint = New();

        Assert.False(blueprint.IsPublic);
        Assert.Null(blueprint.Details);
        Assert.Empty(blueprint.Materials);
    }

    [Fact]
    public void Details_are_kept_as_given_and_replaced_as_a_whole()
    {
        var blueprint = New();

        blueprint.SetDetails(Details(materials: [new("paper", MaterialKind.Material, 2, false), new("printer", MaterialKind.Tool, 1, false)]), T0);
        var first = blueprint.Details!;
        blueprint.SetDetails(Details(ageMin: null, ageMax: null, materials: [new("drill", MaterialKind.Tool, 1, true)]), T0);

        Assert.Equal((8, 14, 25, true, "code-word"), (first.AgeMin, first.AgeMax, first.PrepMinutes, first.Reusable, first.Yields));
        Assert.Equal(["paper", "printer"], first.Materials.Select(m => m.MaterialId));
        Assert.Equal(new MaterialRequirement("drill", MaterialKind.Tool, 1, true), Assert.Single(blueprint.Details!.Materials));
        Assert.Null(blueprint.Details.AgeMin);
    }

    [Fact]
    public void Details_with_nothing_in_them_clear_the_details()
    {
        var blueprint = New();
        blueprint.SetDetails(Details(), T0);

        blueprint.SetDetails(null, T0);

        Assert.Null(blueprint.Details);
        Assert.Empty(blueprint.Materials);
    }

    [Fact]
    public void Text_is_trimmed_and_a_blank_yield_is_none()
    {
        var blueprint = New();

        blueprint.SetDetails(Details(yields: "  "), T0);
        Assert.Null(blueprint.Yields);

        blueprint.SetDetails(Details(yields: " a code word "), T0);
        Assert.Equal("a code word", blueprint.Yields);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(5, 121)]
    [InlineData(12, 8)] // the youngest is older than the oldest
    public void An_age_out_of_range_or_in_the_wrong_order_is_refused(int min, int max)
    {
        var e = Assert.Throws<DomainException>(() => New().SetDetails(Details(ageMin: min, ageMax: max), T0));

        Assert.Equal("blueprint.details.age.invalid", e.Code);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(BlueprintDetails.MaxPrepMinutes + 1)]
    public void Preparation_time_out_of_range_is_refused(int minutes)
    {
        var e = Assert.Throws<DomainException>(() => New().SetDetails(Details(prep: minutes), T0));

        Assert.Equal("blueprint.details.prep.invalid", e.Code);
    }

    [Fact]
    public void A_yield_that_is_too_long_is_refused()
    {
        var e = Assert.Throws<DomainException>(() => New().SetDetails(Details(yields: new string('x', BlueprintDetails.MaxYieldsLength + 1)), T0));

        Assert.Equal("blueprint.details.yields.too-long", e.Code);
    }

    [Fact]
    public void Materials_must_be_distinct_with_a_sensible_quantity_and_a_valid_id()
    {
        var paper = new MaterialRequirement("paper", MaterialKind.Material, 1, false);

        foreach (var bad in new[]
        {
            new[] { paper, paper },
            new[] { paper with { Quantity = 0 } },
            new[] { paper with { Quantity = BlueprintDetails.MaxQuantity + 1 } },
            new[] { paper with { MaterialId = "not valid!" } },
            Enumerable.Range(0, BlueprintDetails.MaxMaterials + 1).Select(i => paper with { MaterialId = $"m{i}" }).ToArray(),
        })
        {
            var e = Assert.Throws<DomainException>(() => New().SetDetails(Details(materials: bad), T0));
            Assert.Equal("blueprint.details.materials.invalid", e.Code);
        }
    }

    [Fact]
    public void A_refused_change_leaves_the_details_as_they_were()
    {
        var blueprint = New();
        blueprint.SetDetails(Details(materials: [new("paper", MaterialKind.Material, 2, false)]), T0);

        Assert.Throws<DomainException>(() => blueprint.SetDetails(Details(ageMin: 99, ageMax: 1), T0.AddHours(1)));

        Assert.Equal(8, blueprint.AgeMin);
        Assert.Equal("paper", Assert.Single(blueprint.Materials).MaterialId);
        Assert.Equal(T0, blueprint.UpdatedAt);
    }

    [Fact]
    public void The_owner_can_publish_and_unpublish()
    {
        var blueprint = New();

        blueprint.SetPublic(true, T0.AddHours(1));
        Assert.True(blueprint.IsPublic);
        Assert.Equal(T0.AddHours(1), blueprint.UpdatedAt);

        blueprint.SetPublic(false, T0.AddHours(2));
        Assert.False(blueprint.IsPublic);
    }
}

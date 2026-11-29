using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Api.Contracts;

public sealed record MaterialDto(
    string Id, string Kind, string Name, IReadOnlyList<string> Tags, IReadOnlyList<string> Affordances, string? Notes)
{
    public static MaterialDto From(Material m, string? language) =>
        new(m.Id, m.Kind.ToString().ToLowerInvariant(), m.Name.Get(language), m.Tags, m.Affordances, m.Notes?.Get(language));
}

public sealed record RecipeMaterialDto(string Id, string Name, int Quantity, bool Optional);

public sealed record RecipeDto(
    string Id,
    string Name,
    string Summary,
    int? AgeMin,
    int? AgeMax,
    int PrepMinutes,
    IReadOnlyList<RecipeMaterialDto> Materials,
    IReadOnlyList<MaterialDto> Tools,
    string Yields,
    bool Reusable,
    IReadOnlyList<string> Languages)
{
    public static RecipeDto From(Recipe r, MaterialCatalogue catalogue, string? language) =>
        new(
            r.Id,
            r.Name.Get(language),
            r.Summary.Get(language),
            r.AgeMin,
            r.AgeMax,
            r.PrepMinutes,
            r.Materials.Select(m => new RecipeMaterialDto(
                m.MaterialId, catalogue.FindMaterial(m.MaterialId)!.Name.Get(language), m.Quantity, m.Optional)).ToList(),
            r.Tools.Select(t => MaterialDto.From(catalogue.FindMaterial(t)!, language)).ToList(),
            r.Yields,
            r.Reusable,
            r.Content.Keys.Order(StringComparer.Ordinal).ToList());
}

/// <summary>A recipe with its content (setup blocks) in one language.</summary>
public sealed record RecipeDetailDto(RecipeDto Recipe, JsonElement Blocks)
{
    public static RecipeDetailDto From(Recipe r, MaterialCatalogue catalogue, string? language)
    {
        using var doc = JsonDocument.Parse(SetupBlockParser.ToJson(r.ContentFor(language)));
        return new RecipeDetailDto(RecipeDto.From(r, catalogue, language), doc.RootElement.Clone());
    }
}

/// <summary>Adds a catalogue recipe to a Scene. <see cref="Language"/> defaults to the language of the request.</summary>
public sealed record AddRecipeRequest(string RecipeId, string? Language);

using System.Text.Json;

namespace WheeHunts.Domain.Blueprints;

/// <summary>A material (or tool) a recipe needs, by its id in the material catalogue.</summary>
public sealed record RecipeMaterial(string Id, int Quantity, bool Optional);

/// <summary>
/// What a Blueprint that is a physical recipe says about itself (design document, section 7.2): who it suits, what it takes
/// to make and what it gives the hunt. The recipe's name and summary are the Blueprint's title and description, and its
/// instructions are the setup blocks of its one scene.
/// </summary>
public sealed record RecipeInfo(
    int? AgeMin,
    int? AgeMax,
    int PrepMinutes,
    IReadOnlyList<RecipeMaterial> Materials,
    IReadOnlyList<string> Tools,
    string Yields,
    bool Reusable)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Reads the stored document. A document that does not parse gives no recipe information rather than an error.</summary>
    public static RecipeInfo? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<RecipeInfo>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

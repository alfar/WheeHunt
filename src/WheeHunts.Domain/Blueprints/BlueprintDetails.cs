using WheeHunts.Domain.Catalogue;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// A material or tool a blueprint needs, by its id in the material catalogue. <see cref="Kind"/> is copied from the
/// catalogue when the details are saved, so a search can tell materials from tools without reading the catalogue.
/// </summary>
public sealed record MaterialRequirement(string MaterialId, MaterialKind Kind, int Quantity, bool Optional);

/// <summary>
/// What a blueprint says about itself for someone who is choosing one (design document, 7.2 and 7.3): who it suits, what it
/// takes to prepare and what it needs. Every part is optional. It is stored as columns and a child table, not as a document,
/// so discovery can filter on it.
/// </summary>
public sealed record BlueprintDetails(
    int? AgeMin,
    int? AgeMax,
    int? PrepMinutes,
    bool Reusable,
    string? Yields,
    IReadOnlyList<MaterialRequirement> Materials)
{
    public const int MaxAge = 120;
    public const int MaxPrepMinutes = 10_080; // a week
    public const int MaxYieldsLength = 200;
    public const int MaxMaterials = 50;
    public const int MaxQuantity = 999;

    /// <summary>True when nothing is said at all (so the blueprint has no details).</summary>
    public bool IsEmpty =>
        AgeMin is null && AgeMax is null && PrepMinutes is null && !Reusable && string.IsNullOrWhiteSpace(Yields) && Materials.Count == 0;

    /// <summary>Checks the values and returns them tidied (text trimmed). Throws a <see cref="DomainException"/> naming the problem.</summary>
    internal BlueprintDetails Validated()
    {
        foreach (var age in new[] { AgeMin, AgeMax }.OfType<int>())
        {
            if (age < 0 || age > MaxAge)
            {
                throw new DomainException(
                    "blueprint.details.age.invalid", $"An age must be between 0 and {MaxAge}.",
                    new Dictionary<string, object?> { ["max"] = MaxAge });
            }
        }

        if (AgeMin is { } min && AgeMax is { } max && min > max)
        {
            throw new DomainException(
                "blueprint.details.age.invalid", $"An age must be between 0 and {MaxAge}.",
                new Dictionary<string, object?> { ["max"] = MaxAge });
        }

        if (PrepMinutes is < 0 or > MaxPrepMinutes)
        {
            throw new DomainException(
                "blueprint.details.prep.invalid", $"Preparation time must be between 0 and {MaxPrepMinutes} minutes.",
                new Dictionary<string, object?> { ["max"] = MaxPrepMinutes });
        }

        var yields = Guard.Optional(Yields, MaxYieldsLength, "blueprint.details.yields");

        if (Materials.Count > MaxMaterials
            || Materials.Any(m => m.Quantity < 1 || m.Quantity > MaxQuantity || !Identifiers.IsValid(m.MaterialId) || !Enum.IsDefined(m.Kind))
            || Materials.Select(m => m.MaterialId).Distinct(StringComparer.Ordinal).Count() != Materials.Count)
        {
            throw new DomainException(
                "blueprint.details.materials.invalid",
                $"Use at most {MaxMaterials} different materials, each once, with a quantity from 1 to {MaxQuantity}.",
                new Dictionary<string, object?> { ["max"] = MaxMaterials, ["maxQuantity"] = MaxQuantity });
        }

        return this with { Yields = yields };
    }
}

/// <summary>One row of the child table: a material a blueprint needs. Rows are replaced as a set when the details change.</summary>
public sealed class BlueprintMaterial
{
    // Required by EF Core.
    private BlueprintMaterial() { }

    internal BlueprintMaterial(MaterialRequirement requirement)
    {
        Id = Guid.CreateVersion7();
        MaterialId = requirement.MaterialId;
        Kind = requirement.Kind;
        Quantity = requirement.Quantity;
        Optional = requirement.Optional;
    }

    public Guid Id { get; private set; }

    public string MaterialId { get; private set; } = null!;

    public MaterialKind Kind { get; private set; }

    public int Quantity { get; private set; }

    public bool Optional { get; private set; }

    internal MaterialRequirement ToRequirement() => new(MaterialId, Kind, Quantity, Optional);
}

namespace WheeHunts.Domain.Blueprints;

/// <summary>
/// Provenance of a copied Blueprint. Stored from day one so sharing and remixing can be added later
/// without a data migration. <see cref="License"/> is reserved and unused for now.
/// </summary>
public sealed record Lineage(Guid? SourceBlueprintId, Guid? SourceAuthorId, string? License);

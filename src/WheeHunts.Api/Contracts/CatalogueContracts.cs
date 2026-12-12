using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Api.Contracts;

public sealed record MaterialDto(
    string Id, string Kind, string Name, IReadOnlyList<string> Tags, IReadOnlyList<string> Affordances, string? Notes)
{
    public static MaterialDto From(Material m, string? language) =>
        new(m.Id, m.Kind.ToString().ToLowerInvariant(), m.Name.Get(language), m.Tags, m.Affordances, m.Notes?.Get(language));
}

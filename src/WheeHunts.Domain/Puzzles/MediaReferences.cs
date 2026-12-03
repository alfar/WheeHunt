using System.Text.Json;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// Finds the uploaded images a block document refers to. Every image reference (see <see cref="MediaReference"/>) that
/// points at an upload has a property named <c>mediaId</c>, wherever it sits in the document: a plain image, or the
/// sheet of a sprite. The host uses this to check that an author attaches only their own images, and the same name
/// is what its "is this image still used?" search for Media looks for in stored content. Keep it that way: a new kind
/// of reference that points at an upload must use the property name <c>mediaId</c> too.
/// </summary>
public static class MediaReferences
{
    public static readonly IReadOnlyList<string> PropertyNames = ["mediaId"];

    public static IReadOnlySet<Guid> In(JsonElement document)
    {
        var ids = new HashSet<Guid>();
        Collect(document, ids);
        return ids;
    }

    private static void Collect(JsonElement element, HashSet<Guid> ids)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (PropertyNames.Contains(property.Name)
                        && property.Value.ValueKind == JsonValueKind.String
                        && Guid.TryParseExact(property.Value.GetString(), "D", out var id))
                    {
                        ids.Add(id);
                    }
                    else
                    {
                        Collect(property.Value, ids);
                    }
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, ids);
                }

                break;
        }
    }
}

using System.Text.Json;

namespace WheeHunts.Domain.Puzzles;

/// <summary>
/// Finds the uploaded images a block document refers to. A block refers to one with a property named
/// <c>mediaId</c> (the image block) or <c>imageMediaId</c> (the hint card), wherever it sits in the document.
/// The host uses this to check that an author attaches only their own images, and the same two names are what its
/// "is this image still used?" search for Media looks for in stored content.
/// </summary>
public static class MediaReferences
{
    public static readonly IReadOnlyList<string> PropertyNames = ["mediaId", "imageMediaId"];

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

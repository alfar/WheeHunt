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

    /// <summary>
    /// The ids of the slots a document uses: every <c>{ "kind": "slot", "slot": "..." }</c> reference in it, wherever it
    /// sits. A Hunt supplies a private photo for each (design document, section 4.2).
    /// </summary>
    public static IReadOnlySet<string> SlotsIn(JsonElement document)
    {
        var slots = new SortedSet<string>(StringComparer.Ordinal);
        CollectSlots(document, slots);
        return slots;
    }

    private static void CollectSlots(JsonElement element, SortedSet<string> slots)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() == "slot"
                    && element.TryGetProperty("slot", out var slot) && slot.ValueKind == JsonValueKind.String && slot.GetString() is { } id)
                {
                    slots.Add(id);
                }

                foreach (var property in element.EnumerateObject())
                {
                    CollectSlots(property.Value, slots);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectSlots(item, slots);
                }

                break;
        }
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

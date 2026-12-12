using System.Text.Json;
using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Domain.Catalogue;

/// <summary>
/// Text in the languages the product speaks. Danish is the default and always present; a missing translation
/// falls back to it.
/// </summary>
public sealed class LocalizedText
{
    public const string DefaultLanguage = "da";

    private readonly IReadOnlyDictionary<string, string> _values;

    public LocalizedText(IReadOnlyDictionary<string, string> values) => _values = values;

    public IEnumerable<string> Languages => _values.Keys;

    public string Get(string? language) =>
        language is not null && _values.TryGetValue(language, out var text) ? text : _values[DefaultLanguage];
}

public enum MaterialKind
{
    /// <summary>Something that is used up or placed in the hunt (a padlock, a CD case).</summary>
    Material,

    /// <summary>Something the parent needs to prepare it and keeps (a printer, a drill).</summary>
    Tool,
}

/// <summary>
/// A kind of thing a recipe needs (design document, section 7.1). Affordances say what it can do
/// (<c>holds-code</c>, <c>locks-container</c>, ...) and are what later discovery matches on.
/// </summary>
public sealed record Material(
    string Id,
    MaterialKind Kind,
    LocalizedText Name,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Affordances,
    LocalizedText? Notes);

/// <summary>A catalogue file that is not valid. Names the file and the path inside it.</summary>
public sealed class CatalogueException(string file, string path, string message) : Exception($"{file} {path}: {message}")
{
    public string File { get; } = file;

    public string Path { get; } = path;
}

/// <summary>The materials and tools, loaded and validated as a whole. Recipes are public blueprints now (see <c>BlueprintDetails</c>).</summary>
public sealed class MaterialCatalogue
{
    private readonly Dictionary<string, Material> _materials;

    internal MaterialCatalogue(IEnumerable<Material> materials)
    {
        _materials = materials.ToDictionary(m => m.Id, StringComparer.Ordinal);
    }

    public static MaterialCatalogue Empty { get; } = new([]);

    public IReadOnlyCollection<Material> Materials => _materials.Values.OrderBy(m => m.Id, StringComparer.Ordinal).ToList();

    public Material? FindMaterial(string id) => _materials.GetValueOrDefault(id);
}

/// <summary>A catalogue file: its name (for error messages) and its JSON text.</summary>
public sealed record CatalogueDocument(string FileName, string Json);

/// <summary>
/// Reads and validates the material catalogue (design document, section 7.1). A material file holds an array of materials.
/// Everything is strict: unknown properties and unknown languages are errors, so a typo never ships.
/// </summary>
public static class CatalogueParser
{
    public static IReadOnlyList<string> Languages { get; } = ["da", "en"];

    public const int MaxTextLength = 4000;

    public static MaterialCatalogue Parse(IEnumerable<CatalogueDocument> materialFiles)
    {
        var materials = new List<Material>();
        foreach (var file in materialFiles)
        {
            foreach (var material in Guarded(file, root => ParseMaterials(root)))
            {
                if (materials.Any(m => m.Id == material.Id))
                {
                    throw new CatalogueException(file.FileName, "$", $"Material id '{material.Id}' is used twice.");
                }

                materials.Add(material);
            }
        }

        return new MaterialCatalogue(materials);
    }

    private static T Guarded<T>(CatalogueDocument file, Func<JsonElement, T> parse)
    {
        try
        {
            using var doc = JsonDocument.Parse(file.Json);
            return parse(doc.RootElement);
        }
        catch (RuleParseException e)
        {
            throw new CatalogueException(file.FileName, e.Path, e.Message);
        }
        catch (JsonException e)
        {
            throw new CatalogueException(file.FileName, "$", $"Not valid JSON: {e.Message}");
        }
    }

    private static IReadOnlyList<Material> ParseMaterials(JsonElement array)
    {
        var items = Obj.Array(array, "$");
        return items.Select((e, i) => ParseMaterial(e, $"$[{i}]")).ToList();
    }

    private static Material ParseMaterial(JsonElement element, string path)
    {
        var o = Obj.Of(element, path);
        var id = CatalogueId(o, "id");

        var kindName = o.String("kind");
        if (!Enum.TryParse<MaterialKind>(kindName, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
        {
            throw new RuleParseException("rules.invalid-value", $"{path}.kind", "Use 'material' or 'tool'.");
        }

        var name = Localized(o, "name", 100);
        var tags = Words(o, "tags");
        var affordances = Words(o, "affordances");
        var notes = o.Has("notes") ? Localized(o, "notes", MaxTextLength) : null;
        o.Finish();
        return new Material(id, kind, name, tags, affordances, notes);
    }

    private static string CatalogueId(Obj o, string name)
    {
        var id = o.String(name);
        if (!Identifiers.IsValid(id) || id.Any(char.IsAsciiLetterUpper))
        {
            throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", "Use lower-case letters, digits, '-' and '_' (at most 64).");
        }

        return id;
    }

    private static LocalizedText Localized(Obj parent, string name, int maxLength)
    {
        var o = parent.Object(name);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in o.Properties())
        {
            if (!Languages.Contains(property.Name))
            {
                throw new RuleParseException("rules.unknown-property", $"{o.Path}.{property.Name}", $"Use one of: {string.Join(", ", Languages)}.");
            }

            if (property.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(property.Value.GetString())
                || property.Value.GetString()!.Length > maxLength)
            {
                throw new RuleParseException("rules.invalid-value", $"{o.Path}.{property.Name}", $"Expected a non-empty text of at most {maxLength} characters.");
            }

            values[property.Name] = property.Value.GetString()!;
        }

        if (!values.ContainsKey(LocalizedText.DefaultLanguage))
        {
            throw new RuleParseException("rules.missing-property", $"{o.Path}.{LocalizedText.DefaultLanguage}", "Danish text is required.");
        }

        return new LocalizedText(values);
    }

    private static IReadOnlyList<string> Words(Obj o, string name)
    {
        var path = $"{o.Path}.{name}";
        IReadOnlyList<JsonElement> items = o.Get(name) is { } v ? Obj.Array(v, path) : [];
        var words = new List<string>();
        for (var i = 0; i < items.Count; i++)
        {
            var word = items[i].ValueKind == JsonValueKind.String ? items[i].GetString()! : "";
            if (!Identifiers.IsValid(word) || word.Any(char.IsAsciiLetterUpper) || words.Contains(word))
            {
                throw new RuleParseException("rules.invalid-value", $"{path}[{i}]", "Use unique lower-case words (letters, digits, '-' and '_').");
            }

            words.Add(word);
        }

        return words;
    }
}

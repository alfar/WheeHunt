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

public sealed record RecipeMaterial(string MaterialId, int Quantity, bool Optional);

/// <summary>
/// A reusable physical puzzle idea (design document, section 7.2). The platform does not understand the physical
/// thing; the recipe is its description. Inserting a recipe into a Scene <em>copies</em> its content into the
/// Scene's setup blocks, where the author edits it like anything else.
/// </summary>
public sealed record Recipe(
    string Id,
    LocalizedText Name,
    LocalizedText Summary,
    int? AgeMin,
    int? AgeMax,
    int PrepMinutes,
    IReadOnlyList<RecipeMaterial> Materials,
    IReadOnlyList<string> Tools,
    string Yields,
    bool Reusable,
    IReadOnlyDictionary<string, IReadOnlyList<SetupBlock>> Content)
{
    /// <summary>The setup blocks in <paramref name="language"/>, or in Danish when there is no such translation.</summary>
    public IReadOnlyList<SetupBlock> ContentFor(string? language) =>
        language is not null && Content.TryGetValue(language, out var blocks) ? blocks : Content[LocalizedText.DefaultLanguage];

    /// <summary>
    /// A copy of the recipe's content to add to a Scene. Block ids are prefixed with the recipe id and made unique
    /// against <paramref name="usedIds"/> (the Scene's existing setup blocks), so the same recipe can be added twice.
    /// </summary>
    public IReadOnlyList<SetupBlock> Instantiate(string? language, IReadOnlySet<string> usedIds)
    {
        var taken = new HashSet<string>(usedIds, StringComparer.Ordinal);
        var result = new List<SetupBlock>();
        foreach (var block in ContentFor(language))
        {
            var baseId = $"{Id}-{block.Id}";
            if (baseId.Length > Identifiers.MaxLength - 4)
            {
                baseId = baseId[..(Identifiers.MaxLength - 4)];
            }

            var id = baseId;
            for (var n = 2; !taken.Add(id); n++)
            {
                id = $"{baseId}-{n}";
            }

            result.Add(block with { Id = id });
        }

        return result;
    }
}

/// <summary>A catalogue file that is not valid. Names the file and the path inside it.</summary>
public sealed class CatalogueException(string file, string path, string message) : Exception($"{file} {path}: {message}")
{
    public string File { get; } = file;

    public string Path { get; } = path;
}

/// <summary>The materials and recipes, loaded and validated as a whole.</summary>
public sealed class MaterialCatalogue
{
    private readonly Dictionary<string, Material> _materials;
    private readonly Dictionary<string, Recipe> _recipes;

    internal MaterialCatalogue(IEnumerable<Material> materials, IEnumerable<Recipe> recipes)
    {
        _materials = materials.ToDictionary(m => m.Id, StringComparer.Ordinal);
        _recipes = recipes.ToDictionary(r => r.Id, StringComparer.Ordinal);
    }

    public static MaterialCatalogue Empty { get; } = new([], []);

    public IReadOnlyCollection<Material> Materials => _materials.Values.OrderBy(m => m.Id, StringComparer.Ordinal).ToList();

    public IReadOnlyCollection<Recipe> Recipes => _recipes.Values.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();

    public Material? FindMaterial(string id) => _materials.GetValueOrDefault(id);

    public Recipe? FindRecipe(string id) => _recipes.GetValueOrDefault(id);
}

/// <summary>A catalogue file: its name (for error messages) and its JSON text.</summary>
public sealed record CatalogueDocument(string FileName, string Json);

/// <summary>
/// Reads and validates the catalogue (design document, section 7). A material file holds an array of materials;
/// a recipe file holds one recipe and is named after it. Everything is strict: unknown properties, unknown
/// languages and references to materials that do not exist are errors, so a typo never ships.
/// </summary>
public static class CatalogueParser
{
    public static IReadOnlyList<string> Languages { get; } = ["da", "en"];

    public static IReadOnlyList<string> Yields { get; } = ["none", "qr-entry", "code-word", "fragment", "letter"];

    public const int MaxTextLength = 4000;

    public static MaterialCatalogue Parse(IEnumerable<CatalogueDocument> materialFiles, IEnumerable<CatalogueDocument> recipeFiles)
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

        var byId = materials.ToDictionary(m => m.Id, StringComparer.Ordinal);
        var recipes = new List<Recipe>();
        foreach (var file in recipeFiles)
        {
            var recipe = Guarded(file, root => ParseRecipe(root, byId));
            var expected = Path.GetFileNameWithoutExtension(file.FileName);
            if (recipe.Id != expected)
            {
                throw new CatalogueException(file.FileName, "$.id", $"The file must be named after the recipe: '{recipe.Id}.json'.");
            }

            if (recipes.Any(r => r.Id == recipe.Id))
            {
                throw new CatalogueException(file.FileName, "$.id", $"Recipe id '{recipe.Id}' is used twice.");
            }

            recipes.Add(recipe);
        }

        return new MaterialCatalogue(materials, recipes);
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

    private static Recipe ParseRecipe(JsonElement element, IReadOnlyDictionary<string, Material> materials)
    {
        var o = Obj.Of(element, "$");
        var id = CatalogueId(o, "id");
        var name = Localized(o, "name", 100);
        var summary = Localized(o, "summary", 500);

        int? ageMin = o.OptionalInt("ageMin", 0);
        int? ageMax = o.OptionalInt("ageMax", 0);
        if (ageMin > ageMax || ageMax > 120)
        {
            throw new RuleParseException("rules.invalid-value", "$.ageMax", "The age range must be ordered and realistic.");
        }

        var prep = o.OptionalInt("prepMinutes", 0) ?? 0;
        if (prep > 24 * 60)
        {
            throw new RuleParseException("rules.invalid-value", "$.prepMinutes", "At most 1440 minutes.");
        }

        var needs = new List<RecipeMaterial>();
        IReadOnlyList<JsonElement> needsArray = o.Get("materials") is { } m ? Obj.Array(m, "$.materials") : [];
        for (var i = 0; i < needsArray.Count; i++)
        {
            var path = $"$.materials[{i}]";
            var item = Obj.Of(needsArray[i], path);
            var materialId = item.String("id");
            if (!materials.TryGetValue(materialId, out var material) || material.Kind != MaterialKind.Material)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.id", $"'{materialId}' is not a known material.");
            }

            if (needs.Any(n => n.MaterialId == materialId))
            {
                throw new RuleParseException("rules.duplicate-id", $"{path}.id", $"'{materialId}' is listed twice.");
            }

            var quantity = item.OptionalInt("quantity", 1) ?? 1;
            if (quantity > 99)
            {
                throw new RuleParseException("rules.invalid-value", $"{path}.quantity", "At most 99.");
            }

            var optional = Bool(item, "optional");
            item.Finish();
            needs.Add(new RecipeMaterial(materialId, quantity, optional));
        }

        var tools = new List<string>();
        IReadOnlyList<JsonElement> toolsArray = o.Get("tools") is { } t ? Obj.Array(t, "$.tools") : [];
        for (var i = 0; i < toolsArray.Count; i++)
        {
            var toolId = toolsArray[i].ValueKind == JsonValueKind.String ? toolsArray[i].GetString()! : "";
            if (!materials.TryGetValue(toolId, out var tool) || tool.Kind != MaterialKind.Tool)
            {
                throw new RuleParseException("rules.invalid-value", $"$.tools[{i}]", $"'{toolId}' is not a known tool.");
            }

            if (tools.Contains(toolId))
            {
                throw new RuleParseException("rules.duplicate-id", $"$.tools[{i}]", $"'{toolId}' is listed twice.");
            }

            tools.Add(toolId);
        }

        var yields = o.OptionalString("yields") ?? "none";
        if (!Yields.Contains(yields))
        {
            throw new RuleParseException("rules.invalid-value", "$.yields", $"Use one of: {string.Join(", ", Yields)}.");
        }

        var reusable = Bool(o, "reusable");
        var content = ParseContent(o.Required("content"));
        o.Finish();

        return new Recipe(id, name, summary, ageMin, ageMax, prep, needs, tools, yields, reusable, content);
    }

    /// <summary>One block list per language. Every language has the same blocks, so inserting never depends on the language.</summary>
    private static IReadOnlyDictionary<string, IReadOnlyList<SetupBlock>> ParseContent(JsonElement element)
    {
        var o = Obj.Of(element, "$.content");
        var content = new Dictionary<string, IReadOnlyList<SetupBlock>>(StringComparer.Ordinal);
        foreach (var property in o.Properties())
        {
            if (!Languages.Contains(property.Name))
            {
                throw new RuleParseException("rules.unknown-property", $"$.content.{property.Name}", $"Use one of: {string.Join(", ", Languages)}.");
            }

            var blocks = SetupBlockParser.Parse(property.Value, $"$.content.{property.Name}");
            if (blocks.Count == 0)
            {
                throw new RuleParseException("rules.invalid-value", $"$.content.{property.Name}", "A recipe needs at least one block.");
            }

            content[property.Name] = blocks;
        }

        if (!content.TryGetValue(LocalizedText.DefaultLanguage, out var defaults))
        {
            throw new RuleParseException("rules.missing-property", $"$.content.{LocalizedText.DefaultLanguage}", "Danish content is required.");
        }

        var shape = defaults.Select(b => (b.Id, b.Section, b.Type)).ToList();
        foreach (var (language, blocks) in content)
        {
            if (!blocks.Select(b => (b.Id, b.Section, b.Type)).SequenceEqual(shape))
            {
                throw new RuleParseException("rules.invalid-value", $"$.content.{language}", "Every language needs the same blocks (ids, sections and types) as Danish.");
            }
        }

        return content;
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

    private static bool Bool(Obj o, string name) =>
        o.Get(name) is not { } v
            ? false
            : v.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? v.GetBoolean()
                : throw new RuleParseException("rules.invalid-value", $"{o.Path}.{name}", "Expected true or false.");
}

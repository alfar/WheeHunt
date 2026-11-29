using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Api.Catalogue;

/// <summary>
/// Reads the catalogue files (the repo's /catalogue folder, copied next to the application) and validates them.
/// An invalid file stops the application at startup, so a broken recipe never reaches an author.
/// </summary>
public static class CatalogueLoader
{
    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, "catalogue");

    public static MaterialCatalogue Load(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The catalogue directory '{directory}' does not exist.");
        }

        return CatalogueParser.Parse(Documents(Path.Combine(directory, "materials")), Documents(Path.Combine(directory, "recipes")));
    }

    private static IEnumerable<CatalogueDocument> Documents(string directory) =>
        Directory.Exists(directory)
            ? Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal)
                .Select(file => new CatalogueDocument(Path.GetFileName(file), File.ReadAllText(file)))
            : [];
}

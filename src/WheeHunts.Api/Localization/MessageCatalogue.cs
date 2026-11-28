using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WheeHunts.Api.Localization;

public interface IMessageCatalogue
{
    /// <summary>
    /// The message for <paramref name="key"/> in the culture's language, falling back to the default
    /// language. Null when no language has the key, so callers can fall back to something else.
    /// </summary>
    string? Find(string key, CultureInfo culture, IReadOnlyDictionary<string, object?>? parameters = null);
}

/// <summary>
/// Messages keyed by stable ids, one flat JSON file per language (<c>/locales/da.json</c>, ...). The same
/// files are meant to be imported by the React apps, so the key is the contract between all of them.
/// A message may contain <c>{name}</c> placeholders.
/// </summary>
public sealed partial class MessageCatalogue : IMessageCatalogue
{
    public const string DefaultLanguage = "da";

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _languages;

    public MessageCatalogue(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> languages)
    {
        if (!languages.ContainsKey(DefaultLanguage))
        {
            throw new ArgumentException($"The default language '{DefaultLanguage}' has no messages.", nameof(languages));
        }

        _languages = languages;
    }

    public IReadOnlyCollection<string> Languages => _languages.Keys.ToList();

    public IReadOnlyDictionary<string, string> Messages(string language) => _languages[language];

    /// <summary>Loads the <c>locales/*.json</c> files embedded in the assembly (see the project file).</summary>
    public static MessageCatalogue LoadEmbedded(Assembly assembly)
    {
        const string prefix = "locales.";
        var languages = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            var language = resource[prefix.Length..^".json".Length];
            using var stream = assembly.GetManifestResourceStream(resource)!;
            languages[language] = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                                  ?? throw new InvalidOperationException($"Locale file '{resource}' is empty.");
        }

        return new MessageCatalogue(languages);
    }

    public string? Find(string key, CultureInfo culture, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        foreach (var language in new[] { culture.TwoLetterISOLanguageName, DefaultLanguage })
        {
            if (_languages.TryGetValue(language, out var messages) && messages.TryGetValue(key, out var template))
            {
                return Format(template, culture, parameters);
            }
        }

        return null;
    }

    public static IReadOnlySet<string> Placeholders(string template) =>
        PlaceholderPattern().Matches(template).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    private static string Format(string template, CultureInfo culture, IReadOnlyDictionary<string, object?>? parameters) =>
        parameters is null || parameters.Count == 0
            ? template
            : PlaceholderPattern().Replace(template, m =>
                parameters.TryGetValue(m.Groups[1].Value, out var value)
                    ? Convert.ToString(value, culture) ?? string.Empty
                    : m.Value); // an unknown placeholder stays visible instead of silently vanishing

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex PlaceholderPattern();
}

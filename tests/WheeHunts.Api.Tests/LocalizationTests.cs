using System.Globalization;
using WheeHunts.Api.Localization;

namespace WheeHunts.Api.Tests;

/// <summary>Guards for the locale files. These need no database or Docker.</summary>
public class LocalizationTests
{
    private static readonly MessageCatalogue Catalogue = MessageCatalogue.LoadEmbedded(typeof(Program).Assembly);

    private static readonly CultureInfo Da = CultureInfo.GetCultureInfo("da-DK");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>
    /// Every code the domain can raise. When you add a DomainException code, add it here and to
    /// locales/*.json; the test below then proves both languages have it (and no stray keys exist).
    /// </summary>
    private static readonly string[] DomainCodes =
    [
        "blueprint.owner.required",
        "blueprint.title.required", "blueprint.title.too-long",
        "blueprint.description.too-long",
        "blueprint.language.too-long",
        "blueprint.details.age.invalid", "blueprint.details.prep.invalid", "blueprint.details.yields.too-long",
        "blueprint.details.materials.invalid", "blueprint.details.material.unknown",
        "scene.title.required", "scene.title.too-long",
        "scene.description.too-long",
        "scene.place.too-long",
        "scene.medium.invalid",
        "scene.not-found",
        "connection.not-found", "connection.self", "connection.duplicate", "connection.unlock.not-enforced",
        "access.email.invalid", "access.email.too-long", "access.email.taken",
        "access.displayName.required", "access.displayName.too-long",
        "access.password.too-short", "access.password.too-long",
        "media.file.required", "media.file.too-large", "media.type.unsupported", "media.image.invalid",
        "media.image.too-many-pixels", "media.visibility.invalid", "media.not-found", "media.variant.unknown",
        "media.forbidden", "media.in-use", "blueprint.media.unavailable",
        "request.invalid",
        "blueprint.not-found", "fragment.empty", "lift.empty", "hunt.empty", "hunt.sessions.max",
        "rules.expected-object", "rules.expected-array", "rules.missing-property", "rules.unknown-property",
        "rules.unknown-type", "rules.invalid-value", "rules.duplicate-interaction", "rules.duplicate-id", "rules.not-allowed",
        "play.join.invalid", "play.start.invalid", "play.start.incomplete", "play.start.limit", "play.session.full", "play.session.ended", "play.conflict", "play.entry.unknown",
        "play.character.elsewhere", "play.character.required", "play.character.unknown", "play.scene.unknown", "play.scene.not-reachable", "play.scene.locked",
        "play.puzzle.not-here", "play.puzzle.not-interactive", "play.items.unavailable", "play.use.not-here",
        "play.attempt.invalid",
    ];

    [Fact]
    public void Danish_and_english_are_both_loaded_and_danish_is_the_default()
    {
        Assert.Contains("da", Catalogue.Languages);
        Assert.Contains("en", Catalogue.Languages);
        Assert.Equal("da", MessageCatalogue.DefaultLanguage);
    }

    [Fact]
    public void All_languages_have_exactly_the_same_keys()
    {
        var da = Catalogue.Messages("da").Keys.Order().ToList();
        var en = Catalogue.Messages("en").Keys.Order().ToList();

        Assert.Equal(da, en);
    }

    [Fact]
    public void All_languages_use_the_same_placeholders_for_each_key()
    {
        foreach (var (key, da) in Catalogue.Messages("da"))
        {
            var en = Catalogue.Messages("en")[key];
            Assert.True(
                MessageCatalogue.Placeholders(da).SetEquals(MessageCatalogue.Placeholders(en)),
                $"'{key}' has different placeholders in da and en.");
        }
    }

    [Fact]
    public void Every_domain_code_has_a_message_and_the_files_hold_nothing_else()
    {
        var expected = DomainCodes.Append("error.domain.title").Order().ToList();

        Assert.Equal(expected, Catalogue.Messages("da").Keys.Order().ToList());
    }

    [Fact]
    public void No_message_is_blank()
    {
        foreach (var language in Catalogue.Languages)
        {
            foreach (var (key, message) in Catalogue.Messages(language))
            {
                Assert.False(string.IsNullOrWhiteSpace(message), $"'{key}' is blank in {language}.");
            }
        }
    }

    [Fact]
    public void Placeholders_are_filled_in_and_the_language_follows_the_culture()
    {
        var parameters = new Dictionary<string, object?> { ["max"] = 200 };

        Assert.Equal("Titlen må højst være på 200 tegn.", Catalogue.Find("blueprint.title.too-long", Da, parameters));
        Assert.Equal("The title must be at most 200 characters.", Catalogue.Find("blueprint.title.too-long", En, parameters));
    }

    [Fact]
    public void An_unsupported_language_falls_back_to_danish()
    {
        var german = CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal("Titlen skal udfyldes.", Catalogue.Find("blueprint.title.required", german));
    }

    [Fact]
    public void An_unknown_key_returns_null_so_the_caller_can_fall_back()
    {
        Assert.Null(Catalogue.Find("no.such.key", Da));
    }

    [Fact]
    public void A_placeholder_without_a_value_stays_visible()
    {
        var message = Catalogue.Find("blueprint.title.too-long", En, new Dictionary<string, object?> { ["other"] = 1 });

        Assert.Equal("The title must be at most {max} characters.", message);
    }

    [Fact]
    public void A_catalogue_without_the_default_language_is_rejected()
    {
        var onlyEnglish = new Dictionary<string, IReadOnlyDictionary<string, string>> { ["en"] = new Dictionary<string, string>() };

        Assert.Throws<ArgumentException>(() => new MessageCatalogue(onlyEnglish));
    }
}

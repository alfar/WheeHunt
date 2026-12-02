using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Images uploaded to Media, referred to by id from an image block, a hint card or a setup block. The domain
/// knows nothing about Media: it checks that the id is well formed and puts it in the view for the host to resolve.
/// </summary>
public class MediaImageTests
{
    private const string Id = "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b";
    private const string OtherId = "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5c";

    // --- image block ---

    [Fact]
    public void An_image_block_can_show_an_uploaded_image_and_the_view_carries_its_id_not_an_address()
    {
        var type = PuzzleHelpers.Type("image");
        var config = J($$"""{ "mediaId": "{{Id}}", "alt": "A red pot", "caption": "Look" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.False(type.Interactive);
        Assert.Equal(Id, (string?)view["mediaId"]);
        Assert.False(view.ContainsKey("url"));
        Assert.Equal("A red pot", (string?)view["alt"]);
        Assert.Equal("Look", (string?)view["caption"]);
    }

    [Fact]
    public void An_image_block_can_still_show_an_address()
    {
        var type = PuzzleHelpers.Type("image");
        var config = J("""{ "url": "https://example.test/x.png", "alt": "A box" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Equal("https://example.test/x.png", (string?)view["url"]);
        Assert.False(view.ContainsKey("mediaId"));
    }

    [Theory]
    [InlineData("""{ "alt": "x" }""")]                                                                 // neither
    [InlineData("""{ "url": "https://e.test/a.png", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b", "alt": "x" }""")] // both
    [InlineData("""{ "mediaId": "not-a-guid", "alt": "x" }""")]
    [InlineData("""{ "mediaId": "0198a1b2c3d47e5f8a9b0c1d2e3f4a5b", "alt": "x" }""")]                   // not the 36-character form
    [InlineData("""{ "mediaId": "{0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b}", "alt": "x" }""")]
    [InlineData("""{ "mediaId": "00000000-0000-0000-0000-000000000000", "alt": "x" }""")]
    [InlineData("""{ "mediaId": 7, "alt": "x" }""")]
    [InlineData("""{ "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }""")]                         // alt text is required
    [InlineData("""{ "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b", "alt": "x", "extra": 1 }""")]
    public void Invalid_image_blocks_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("image", config));

    // --- hint card ---

    [Fact]
    public void A_hint_card_can_show_an_uploaded_image()
    {
        var type = PuzzleHelpers.Type("hint-card");
        var config = J($$"""{ "text": "Look under the pot.", "imageMediaId": "{{Id}}", "imageAlt": "A red pot" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Equal(Id, (string?)view["image"]!["mediaId"]);
        Assert.Null(view["image"]!["url"]);
        Assert.Equal("A red pot", (string?)view["image"]!["alt"]);
    }

    [Theory]
    [InlineData("""{ "text": "x", "imageUrl": "https://e.test/a.png", "imageMediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b", "imageAlt": "a" }""")] // both
    [InlineData("""{ "text": "x", "imageMediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }""")]   // alt text is required with an image
    [InlineData("""{ "text": "x", "imageMediaId": "nope", "imageAlt": "a" }""")]
    public void Invalid_uploaded_images_on_hint_cards_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("hint-card", config));

    // --- setup blocks ---

    [Fact]
    public void A_setup_block_can_show_an_uploaded_image()
    {
        var blocks = SetupBlockParser.Parse($$"""
            [ { "id": "photo", "section": "setup", "type": "image", "config": { "mediaId": "{{Id}}", "alt": "The hole" } } ]
            """);

        Assert.Single(blocks);
        Assert.Equal("image", blocks[0].Type);
    }

    // --- finding the references ---

    [Fact]
    public void References_are_found_wherever_they_sit_in_a_block_document()
    {
        var document = J($$"""
            [ { "id": "a", "type": "image", "config": { "mediaId": "{{Id}}", "alt": "x" } },
              { "id": "b", "type": "hint-card", "config": { "text": "x", "imageMediaId": "{{OtherId}}", "imageAlt": "y" } },
              { "id": "c", "type": "text", "config": { "text": "no image" } } ]
            """);

        var ids = MediaReferences.In(document);

        Assert.Equal([Guid.Parse(Id), Guid.Parse(OtherId)], ids.OrderBy(i => i));
    }

    [Fact]
    public void Only_well_formed_references_under_the_two_property_names_count()
    {
        var document = J($$"""
            [ { "config": { "url": "https://e.test/{{Id}}.png" } },
              { "config": { "mediaIdentifier": "{{Id}}" } },
              { "config": { "text": "mediaId {{Id}}" } },
              { "config": { "mediaId": "not-a-guid" } },
              { "config": { "mediaId": 5 } } ]
            """);

        Assert.Empty(MediaReferences.In(document));
    }

    [Fact]
    public void The_same_image_used_twice_is_one_reference()
    {
        var document = J($$"""
            [ { "config": { "mediaId": "{{Id}}" } }, { "config": { "mediaId": "{{Id}}" } } ]
            """);

        Assert.Single(MediaReferences.In(document));
    }
}

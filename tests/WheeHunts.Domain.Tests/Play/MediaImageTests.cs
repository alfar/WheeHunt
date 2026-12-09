using WheeHunts.Domain.Blueprints;
using WheeHunts.Domain.Puzzles;
using static WheeHunts.Domain.Tests.Play.PlayFixtures;

namespace WheeHunts.Domain.Tests.Play;

/// <summary>
/// Images in blocks are given as a MediaReference: an uploaded asset, an address, a cell of a sprite sheet or a slot.
/// The domain knows nothing about Media: it checks that the value is well formed and puts it in the view for the
/// host to resolve.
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
        var config = J($$"""{ "image": { "kind": "asset", "mediaId": "{{Id}}" }, "alt": "A red pot", "caption": "Look" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.False(type.Interactive);
        Assert.Equal(Id, (string?)view["image"]!["mediaId"]);
        Assert.Null(view["image"]!["url"]);
        Assert.Equal("A red pot", (string?)view["alt"]);
        Assert.Equal("Look", (string?)view["caption"]);
    }

    [Fact]
    public void An_image_block_can_show_an_address()
    {
        var type = PuzzleHelpers.Type("image");
        var config = J("""{ "image": { "kind": "url", "url": "https://example.test/x.png" }, "alt": "A box" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Equal("https://example.test/x.png", (string?)view["image"]!["url"]);
        Assert.Null(view["image"]!["mediaId"]);
    }

    [Fact]
    public void An_image_block_can_show_one_cell_of_a_sprite_sheet()
    {
        var type = PuzzleHelpers.Type("image");
        var config = J($$"""
            { "image": { "kind": "sprite", "sheet": { "kind": "asset", "mediaId": "{{Id}}" }, "columns": 4, "rows": 3, "index": 11 }, "alt": "Key" }
            """);
        type.ValidateConfig(config, "$");

        var image = type.View(config, PuzzleHelpers.Fresh)["image"]!;

        Assert.Equal(Id, (string?)image["mediaId"]); // the sheet; the host swaps it for an address
        Assert.Equal(4, (int?)image["sprite"]!["columns"]);
        Assert.Equal(3, (int?)image["sprite"]!["rows"]);
        Assert.Equal(11, (int?)image["sprite"]!["index"]);
    }

    [Fact]
    public void An_image_block_with_no_image_yet_shows_no_image()
    {
        var type = PuzzleHelpers.Type("image");
        var config = J("""{ "image": { "kind": "none" }, "alt": "The screwdriver" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Null(view["image"]);
        Assert.Equal("The screwdriver", (string?)view["alt"]); // the description still shows
    }

    [Theory]
    [InlineData("""{ "alt": "x" }""")]                                                                  // no image
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" } }""")] // alt text is required
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }, "alt": "x", "extra": 1 }""")]
    [InlineData("""{ "image": "https://e.test/a.png", "alt": "x" }""")]                                  // not an object
    [InlineData("""{ "image": { "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }, "alt": "x" }""")]   // no kind
    [InlineData("""{ "image": { "kind": "emoji", "value": "x" }, "alt": "x" }""")]                       // unknown kind
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "not-a-guid" }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "0198a1b2c3d47e5f8a9b0c1d2e3f4a5b" }, "alt": "x" }""")] // not the 36-character form
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "{0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b}" }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "00000000-0000-0000-0000-000000000000" }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "asset", "mediaId": 7 }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "asset", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b", "url": "https://e.test/a.png" }, "alt": "x" }""")] // mixed kinds
    [InlineData("""{ "image": { "kind": "url", "url": "javascript:alert(1)" }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "url", "url": "//evil.example/a.png" }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "none", "url": "https://e.test/a.png" }, "alt": "x" }""")]            // an empty image carries nothing
    [InlineData("""{ "image": { "kind": "slot", "slot": "screwdriver" }, "alt": "x" }""")]                  // slots are gone
    [InlineData("""{ "image": { "kind": "sprite", "columns": 2, "rows": 2, "index": 0 }, "alt": "x" }""")] // no sheet
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "none" }, "columns": 2, "rows": 2, "index": 0 }, "alt": "x" }""")] // a sheet cannot be empty
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "sprite", "sheet": { "kind": "url", "url": "/a.png" }, "columns": 1, "rows": 1, "index": 0 }, "columns": 2, "rows": 2, "index": 0 }, "alt": "x" }""")] // no nesting
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "url", "url": "/a.png" }, "columns": 2, "rows": 2, "index": 4 }, "alt": "x" }""")] // index past the last cell
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "url", "url": "/a.png" }, "columns": 2, "rows": 2, "index": -1 }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "url", "url": "/a.png" }, "columns": 0, "rows": 2, "index": 0 }, "alt": "x" }""")]
    [InlineData("""{ "image": { "kind": "sprite", "sheet": { "kind": "url", "url": "/a.png" }, "columns": 33, "rows": 2, "index": 0 }, "alt": "x" }""")]
    public void Invalid_image_blocks_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("image", config));

    // --- hint card ---

    [Fact]
    public void A_hint_card_can_show_an_uploaded_image()
    {
        var type = PuzzleHelpers.Type("hint-card");
        var config = J($$"""{ "text": "Look under the pot.", "image": { "kind": "asset", "mediaId": "{{Id}}" }, "imageAlt": "A red pot" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Equal(Id, (string?)view["image"]!["mediaId"]);
        Assert.Null(view["image"]!["url"]);
        Assert.Equal("A red pot", (string?)view["imageAlt"]);
    }

    [Fact]
    public void A_hint_card_with_no_image_yet_shows_its_text_only()
    {
        var type = PuzzleHelpers.Type("hint-card");
        var config = J("""{ "text": "Look where the tools live.", "image": { "kind": "none" }, "imageAlt": "The toolbox" }""");
        type.ValidateConfig(config, "$");

        var view = type.View(config, PuzzleHelpers.Fresh);

        Assert.Null(view["image"]);
        Assert.Equal("Look where the tools live.", (string?)view["text"]);
    }

    [Theory]
    [InlineData("""{ "text": "x", "image": { "kind": "asset", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" } }""")] // alt text is required with an image
    [InlineData("""{ "text": "x", "image": { "kind": "asset", "mediaId": "nope" }, "imageAlt": "a" }""")]
    [InlineData("""{ "text": "x", "image": { "kind": "url", "url": "https://e.test/a.png", "mediaId": "0198a1b2-c3d4-7e5f-8a9b-0c1d2e3f4a5b" }, "imageAlt": "a" }""")]
    public void Invalid_images_on_hint_cards_are_rejected(string config) =>
        Assert.StartsWith("rules.", PuzzleHelpers.ConfigError("hint-card", config));

    // --- setup blocks ---

    [Fact]
    public void A_setup_block_can_show_an_uploaded_image()
    {
        var blocks = SetupBlockParser.Parse($$"""
            [ { "id": "photo", "section": "setup", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{Id}}" }, "alt": "The hole" } } ]
            """);

        Assert.Single(blocks);
        Assert.Equal("image", blocks[0].Type);
    }

    // --- finding the references ---

    [Fact]
    public void References_are_found_wherever_they_sit_in_a_block_document()
    {
        var document = J($$"""
            [ { "id": "a", "type": "image", "config": { "image": { "kind": "asset", "mediaId": "{{Id}}" }, "alt": "x" } },
              { "id": "b", "type": "hint-card", "config": { "text": "x", "image": { "kind": "asset", "mediaId": "{{OtherId}}" }, "imageAlt": "y" } },
              { "id": "c", "type": "text", "config": { "text": "no image" } } ]
            """);

        var ids = MediaReferences.In(document);

        Assert.Equal([Guid.Parse(Id), Guid.Parse(OtherId)], ids.OrderBy(i => i));
    }

    [Fact]
    public void The_sheet_of_a_sprite_counts_as_a_reference()
    {
        var document = J($$"""
            [ { "id": "a", "type": "image", "config": { "image": { "kind": "sprite", "sheet": { "kind": "asset", "mediaId": "{{Id}}" }, "columns": 2, "rows": 2, "index": 1 }, "alt": "x" } } ]
            """);

        Assert.Equal([Guid.Parse(Id)], MediaReferences.In(document));
    }

    [Fact]
    public void Only_well_formed_references_under_the_property_name_count()
    {
        var document = J($$"""
            [ { "config": { "url": "https://e.test/{{Id}}.png" } },
              { "config": { "mediaIdentifier": "{{Id}}" } },
              { "config": { "imageMediaId": "{{Id}}" } },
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
